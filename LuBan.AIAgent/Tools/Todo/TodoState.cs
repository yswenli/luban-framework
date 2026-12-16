/****************************************************************************
  _           ____                ______                     __          __        _
 | |         |  _ \              |  ____|                    \ \        / /       | |
 | |    _   _| |_) | __ _ _ __   | |__ _ __ __ _ _ __ ___   __\ \  /\  / /__  _ __| | __
 | |   | | | |  _ < / _` | '_ \  |  __| '__/ _` | '_ ` _ \ / _ \ \/  \/ / _ \| '__| |/ /
 | |___| |_| | |_) | (_| | | | |_| |  | | | (_| | | | | | |  __/\  /\  / (_) | |  |   <
 |______\__,_|____/ \__,_|_| |_(_)_|  |_|  \__,_|_| |_| |_|\___| \/  \/ \___/|_|  |_|\_\
*Copyright @ yswenli All Rights Reserved.
*CLR版本： .net10.0
*命名空间：LuBan.AIAgent.Tools.Todo
*文件名： TodoState
*描述：会话待办状态模型、状态存储抽象与变更通知队列
*
*****************************************************************************/

namespace LuBan.AIAgent.Tools.Todo;

/// <summary>
/// 会话待办清单权威快照（下发给客户端与持久化的对外形态）。
/// </summary>
public sealed class TodoSnapshot
{
    /// <summary>会话内单调递增版本号，从 1 开始；清空为 <c>[]</c> 后仍递增。</summary>
    public int Revision { get; set; }

    /// <summary>服务端提交时刻（Unix 毫秒），仅展示/兼容用，不参与新旧判定。</summary>
    public long UpdatedAt { get; set; }

    /// <summary>完整有序待办项列表。</summary>
    public List<TodoItem> Todos { get; set; } = [];

    /// <summary>深拷贝，避免调用方修改内部状态。</summary>
    public TodoSnapshot Clone() => new()
    {
        Revision = Revision,
        UpdatedAt = UpdatedAt,
        Todos = Todos.Select(item => item.Clone()).ToList()
    };
}

/// <summary>
/// 会话待办状态（含内部字段 <see cref="NextId"/>，只存库、不下发客户端）。
/// </summary>
public sealed class TodoState
{
    /// <summary>会话内单调递增版本号。</summary>
    public int Revision { get; set; }

    /// <summary>最近提交时刻（Unix 毫秒）。</summary>
    public long UpdatedAt { get; set; }

    /// <summary>下一个可分配的条目序号（会话内递增，不随清空复位）。</summary>
    public int NextId { get; set; }

    /// <summary>完整有序待办项列表。</summary>
    public List<TodoItem> Todos { get; set; } = [];

    /// <summary>深拷贝。</summary>
    public TodoState Clone() => new()
    {
        Revision = Revision,
        UpdatedAt = UpdatedAt,
        NextId = NextId,
        Todos = Todos.Select(item => item.Clone()).ToList()
    };

    /// <summary>转成对外快照（不含 <see cref="NextId"/>）。</summary>
    public TodoSnapshot ToSnapshot() => new()
    {
        Revision = Revision,
        UpdatedAt = UpdatedAt,
        Todos = Todos.Select(item => item.Clone()).ToList()
    };
}

/// <summary>
/// 会话待办权威状态存储。实现负责原子性与会话隔离。
/// </summary>
public interface ITodoStateStore
{
    /// <summary>读取会话待办状态；从未建立过返回 null。</summary>
    /// <param name="sessionId">会话标识。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    Task<TodoState?> GetAsync(string sessionId, CancellationToken cancellationToken = default);

    /// <summary>以 CAS 方式提交新状态。仅当 store 当前版本等于 <paramref name="expectedRevision"/> 时写入。</summary>
    /// <param name="sessionId">会话标识。</param>
    /// <param name="expectedRevision">提交前读取到的版本号（无状态时为 0）。</param>
    /// <param name="newState">新状态（已带新的 Revision/UpdatedAt）。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>提交成功返回 true；版本冲突返回 false。</returns>
    Task<bool> CommitAsync(string sessionId, int expectedRevision, TodoState newState, CancellationToken cancellationToken = default);

    /// <summary>删除会话待办状态（会话被删除时调用）。</summary>
    /// <param name="sessionId">会话标识。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    Task DeleteAsync(string sessionId, CancellationToken cancellationToken = default);
}

/// <summary>
/// 进程内存兜底实现（无宿主/测试用）。生产宿主应显式注册持久化实现。
/// </summary>
public sealed class InMemoryTodoStateStore : ITodoStateStore
{
    private readonly object _sync = new();
    private readonly Dictionary<string, TodoState> _states = new(StringComparer.Ordinal);

    /// <inheritdoc />
    public Task<TodoState?> GetAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        lock (_sync)
        {
            return Task.FromResult(_states.TryGetValue(Key(sessionId), out var state) ? state.Clone() : null);
        }
    }

    /// <inheritdoc />
    public Task<bool> CommitAsync(string sessionId, int expectedRevision, TodoState newState, CancellationToken cancellationToken = default)
    {
        lock (_sync)
        {
            var key = Key(sessionId);
            var currentRevision = _states.TryGetValue(key, out var current) ? current.Revision : 0;
            if (currentRevision != expectedRevision)
            {
                return Task.FromResult(false);
            }

            _states[key] = newState.Clone();
            return Task.FromResult(true);
        }
    }

    /// <inheritdoc />
    public Task DeleteAsync(string sessionId, CancellationToken cancellationToken = default)
    {
        lock (_sync)
        {
            _states.Remove(Key(sessionId));
        }
        return Task.CompletedTask;
    }

    /// <summary>清空全部会话状态（测试用）。</summary>
    public void Clear()
    {
        lock (_sync)
        {
            _states.Clear();
        }
    }

    private static string Key(string? sessionId) => string.IsNullOrWhiteSpace(sessionId) ? string.Empty : sessionId;
}

/// <summary>
/// 会话级待办变更通知队列：工具提交成功后入队，<c>AgentHost</c> 在处理工具结果后按序排空并转为流事件。
/// </summary>
/// <remarks>注册为会话级 scoped，与 <c>TodoToolPlugin</c> 共用同一会话容器实例。</remarks>
public sealed class TodoChangeNotifier
{
    private readonly ConcurrentQueue<TodoSnapshot> _pending = new();

    /// <summary>提交成功后登记一个已变更快照（在会话提交锁内调用以保证 revision 顺序）。</summary>
    /// <param name="snapshot">已提交的完整快照。</param>
    public void Enqueue(TodoSnapshot snapshot) => _pending.Enqueue(snapshot);

    /// <summary>取出当前全部待发快照（按入队顺序）。</summary>
    public IReadOnlyList<TodoSnapshot> Drain()
    {
        if (_pending.IsEmpty)
        {
            return [];
        }

        var list = new List<TodoSnapshot>();
        while (_pending.TryDequeue(out var snapshot))
        {
            list.Add(snapshot);
        }
        return list;
    }

    /// <summary>丢弃全部未发通知（轮次边界清理，避免被取消轮次的残留通知串轮）。</summary>
    public void Clear()
    {
        while (_pending.TryDequeue(out _)) { }
    }
}

/// <summary>
/// 待办 content 归一化：Trim、连续空白折叠、Unicode NFKC（全角转半角等）、大小写不敏感。
/// 只用于匹配键，不改写展示文本。
/// </summary>
public static class TodoContentNormalizer
{
    /// <summary>生成用于内容匹配的归一化键。</summary>
    /// <param name="content">原始 content。</param>
    /// <returns>归一化键；空白内容返回空字符串。</returns>
    public static string NormalizeKey(string? content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return string.Empty;
        }

        var normalized = content.Normalize(NormalizationForm.FormKC);
        var builder = new StringBuilder(normalized.Length);
        var pendingSpace = false;
        foreach (var ch in normalized)
        {
            if (char.IsWhiteSpace(ch))
            {
                pendingSpace = builder.Length > 0;
                continue;
            }

            if (pendingSpace)
            {
                builder.Append(' ');
                pendingSpace = false;
            }
            builder.Append(ch);
        }
        return builder.ToString();
    }
}
