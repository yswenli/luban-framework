/****************************************************************************
  _           ____                ______                     __          __        _
 | |         |  _ \              |  ____|                    \ \        / /       | |
 | |    _   _| |_) | __ _ _ __   | |__ _ __ __ _ _ __ ___   __\ \  /\  / /__  _ __| | __
 | |   | | | |  _ < / _` | '_ \  |  __| '__/ _` | '_ ` _ \ / _ \ \/  \/ / _ \| '__| |/ /
 | |___| |_| | |_) | (_| | | | |_| |  | | | (_| | | | | | |  __/\  /\  / (_) | |  |   <
 |______\__,_|____/ \__,_|_| |_(_)_|  |_|  \__,_|_| |_| |_|\___| \/  \/ \___/|_|  |_|\_\
*Copyright @ yswenli All Rights Reserved.
*CLR版本： .net10.0
*机器名称：WALLE
*公司名称：Walle
*命名空间：LuBan.AIAgent.Tools.Todo
*文件名： TodoToolGroup
*版本号： V1.0.0.0
*唯一标识：e5b91c72-0d48-4a3f-b6e2-8c1f7d3a5e84
*当前的用户域：WALLE
*创建人：yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/12/1
*描述：会话待办清单工具实现（TodoWrite）
*
*****************************************************************************/

using System.ComponentModel;
using System.Text;

namespace LuBan.AIAgent.Tools.Todo;

/// <summary>
/// 单条待办项。
/// </summary>
public sealed class TodoItem
{
    /// <summary>条目标识：由工具返回（如 t1），更新已有项时回传；新建清单可省略。</summary>
    [Description("待办项标识（由 TodoWrite 返回，如 t1）；更新已有项时回传，新建清单可省略")]
    public string? Id { get; set; }

    /// <summary>待办内容（祈使句，如「补充单元测试」）。</summary>
    [Description("待办内容，祈使句，如「补充单元测试」")]
    public string Content { get; set; } = "";

    /// <summary>状态：pending / in_progress / completed。</summary>
    [Description("状态：pending（待处理）、in_progress（进行中）、completed（已完成）")]
    public string Status { get; set; } = "pending";

    /// <summary>进行中时的展示文案（如「正在补充单元测试」）；可省略。</summary>
    [Description("进行中时的展示文案（如「正在补充单元测试」）；非进行中可省略")]
    public string? ActiveForm { get; set; }

    /// <summary>深拷贝。</summary>
    public TodoItem Clone() => new()
    {
        Id = Id,
        Content = Content,
        Status = Status,
        ActiveForm = ActiveForm
    };
}

/// <summary>
/// 会话待办清单工具实现。权威状态由 <see cref="ITodoStateStore"/> 托管：
/// <c>mode=replace</c> 提交完整新清单（或空数组清空）；<c>mode=merge</c> 只按 id 或原文 content 更新已有项状态，
/// 不会新增/改名/重排（未命中整次失败）。语义无变化不递增版本、不发事件。
/// </summary>
public class TodoToolGroup
{
    /// <summary>工具组名。</summary>
    public const string GroupName = "todo";

    /// <summary>对外暴露的工具名。</summary>
    public const string ToolName = "TodoWrite";

    private const string StatusPending = "pending";
    private const string StatusInProgress = "in_progress";
    private const string StatusCompleted = "completed";

    /// <summary>清单条目上限。</summary>
    public const int MaxItems = 50;

    private static readonly TimeSpan SessionLockTimeout = TimeSpan.FromSeconds(10);

    /// <summary>按会话串行化提交（进程内），与存储 CAS 共同保证 revision 单调。</summary>
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> SessionLocks = new(StringComparer.Ordinal);

    private readonly ITodoStateStore _store;
    private readonly TodoChangeNotifier? _notifier;
    private readonly Func<string?>? _scopeKeyProvider;

    /// <summary>创建待办工具组。</summary>
    /// <param name="stateStore">权威状态存储；null 时使用进程内存兜底实现。</param>
    /// <param name="notifier">变更通知队列（提交成功后入队，由宿主转流事件）；可为 null。</param>
    /// <param name="scopeKeyProvider">会话标识提供者（用于状态隔离）；可为 null。</param>
    public TodoToolGroup(
        ITodoStateStore? stateStore = null,
        TodoChangeNotifier? notifier = null,
        Func<string?>? scopeKeyProvider = null)
    {
        _store = stateStore ?? new InMemoryTodoStateStore();
        _notifier = notifier;
        _scopeKeyProvider = scopeKeyProvider;
    }

    /// <summary>
    /// 写入会话待办清单：<c>replace</c> 提交完整新清单/清空，<c>merge</c> 只按 id 或原文 content 更新已有项状态。
    /// </summary>
    /// <param name="todos">待办项；replace 要求完整清单，merge 只需变更项。</param>
    /// <param name="mode">必填：replace（整体覆盖/清空）或 merge（按 id 或原文 content 只改已有项状态）。</param>
    /// <param name="removeCompleted">merge 模式下是否顺便移除已完成项，默认 false。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>渲染后的完整清单文本（每行带 id 与完成计数）。</returns>
    [Description("更新会话待办清单（供界面展示进度）。mode 必填：首次建立清单、重定计划（含用户改变方向/改做新任务）、新增/改名/删除/重排、清空用 replace 并传完整新清单（空数组清空）；日常进度更新用 merge，按 id 或原文 content 只改已有项状态，merge 不会新增/改名/重排，未命中会失败；空数组 + merge（removeCompleted=false）无效果。")]
    public async Task<ToolResult<string>> TodoWriteAsync(
        [Description("待办项列表。replace 为完整新清单（空数组表示清空）；merge 只需变更项（带 id 或与原文一致的 content）")] List<TodoItem>? todos,
        [Description("更新模式（必填）：replace（提交完整新清单/清空）或 merge（只按 id 或原文 content 更新已有项状态）")] string? mode,
        [Description("merge 模式下是否同时移除已完成项，默认 false")] bool removeCompleted = false,
        CancellationToken cancellationToken = default)
    {
        var modeText = mode?.Trim();
        if (string.IsNullOrEmpty(modeText))
        {
            return ToolResult.Fail<string>(
                "mode 必填：replace（提交完整新清单或空数组清空）或 merge（只按 id 或原文 content 更新已有项状态）。");
        }

        bool isMerge;
        if (string.Equals(modeText, "merge", StringComparison.OrdinalIgnoreCase))
        {
            isMerge = true;
        }
        else if (string.Equals(modeText, "replace", StringComparison.OrdinalIgnoreCase))
        {
            isMerge = false;
        }
        else
        {
            return ToolResult.Fail<string>(
                $"未知的 mode「{mode}」：只支持 replace（提交完整新清单/清空）或 merge（只按 id 或原文 content 更新已有项状态）。");
        }

        var items = todos ?? [];
        if (items.Count > MaxItems)
        {
            return ToolResult.Fail<string>($"待办清单最多 {MaxItems} 项，当前传入 {items.Count} 项，请合并或拆分任务。");
        }

        var sessionId = ScopeKey();
        var gate = SessionLocks.GetOrAdd(sessionId, static _ => new SemaphoreSlim(1, 1));
        if (!await gate.WaitAsync(SessionLockTimeout, cancellationToken).ConfigureAwait(false))
        {
            return ToolResult.Fail<string>("待办清单正在被其他调用更新，等待超时，请重试。");
        }

        try
        {
            var current = await _store.GetAsync(sessionId, cancellationToken).ConfigureAwait(false) ?? new TodoState();

            // CAS 冲突最多重试一次（同一进程内已有会话锁，冲突只会来自跨进程共享存储）
            for (var attempt = 0; attempt < 2; attempt++)
            {
                var build = isMerge
                    ? BuildMerge(current, items, removeCompleted)
                    : BuildReplace(current, items);

                if (!build.Success)
                {
                    return ToolResult.Fail<string>(build.Error!);
                }

                var candidate = build.State!;
                if (string.Equals(Fingerprint(current.Todos), Fingerprint(candidate.Todos), StringComparison.Ordinal))
                {
                    return ToolResult.Ok(RenderList(current), "清单未变化");
                }

                candidate.Revision = current.Revision + 1;
                candidate.UpdatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

                var committed = await _store.CommitAsync(sessionId, current.Revision, candidate, cancellationToken).ConfigureAwait(false);
                if (!committed)
                {
                    current = await _store.GetAsync(sessionId, cancellationToken).ConfigureAwait(false) ?? new TodoState();
                    continue;
                }

                // 在提交锁内入队，保证通知队列按 revision 递增
                _notifier?.Enqueue(candidate.ToSnapshot());

                if (candidate.Todos.Count == 0)
                {
                    return ToolResult.Ok("待办清单已清空。", "待办清单已清空");
                }

                var completed = candidate.Todos.Count(item => item.Status == StatusCompleted);
                var data = RenderList(candidate) + BuildUnknownStatusNote(build.UnknownStatuses);
                return ToolResult.Ok(data, $"待办已更新：{completed}/{candidate.Todos.Count} 已完成");
            }

            return ToolResult.Fail<string>("待办清单已被其他调用修改，请重试。");
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>replace：提交完整新清单（或空数组清空）。</summary>
    private static BuildResult BuildReplace(TodoState current, IReadOnlyList<TodoItem> items)
    {
        var candidate = new List<TodoItem>(items.Count);
        var usedIds = new HashSet<string>(StringComparer.Ordinal);
        var usedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var nextId = current.NextId;
        var unknownStatuses = new List<string>();

        var existingById = new Dictionary<string, TodoItem>(StringComparer.Ordinal);
        foreach (var existing in current.Todos)
        {
            if (!string.IsNullOrEmpty(existing.Id))
            {
                existingById[existing.Id] = existing;
            }
        }

        foreach (var item in items)
        {
            if (item is null || string.IsNullOrWhiteSpace(item.Content))
            {
                return BuildResult.Failed(
                    "待办内容不能为空：每一项都必须有 content；如需清空请用 replace 传空数组。");
            }

            var content = item.Content.Trim();
            var key = TodoContentNormalizer.NormalizeKey(content);
            if (string.IsNullOrEmpty(key))
            {
                return BuildResult.Failed("待办内容不能为空：每一项都必须有 content。");
            }

            if (!usedKeys.Add(key))
            {
                return BuildResult.Failed($"待办内容重复：「{content}」在清单中出现了多次，请合并为一项。");
            }

            var status = ParseStatus(item.Status, unknownStatuses);
            var activeForm = status == StatusInProgress ? TextOrNull(item.ActiveForm) : null;

            string? id = null;
            var requestedId = TextOrNull(item.Id);
            if (requestedId != null && existingById.ContainsKey(requestedId))
            {
                id = requestedId;
            }
            else
            {
                var matches = current.Todos
                    .Where(existing => string.Equals(
                        TodoContentNormalizer.NormalizeKey(existing.Content), key, StringComparison.OrdinalIgnoreCase))
                    .ToList();
                if (matches.Count == 1)
                {
                    id = matches[0].Id;
                }
            }

            if (!string.IsNullOrEmpty(id))
            {
                if (!usedIds.Add(id))
                {
                    return BuildResult.Failed($"待办 id「{id}」在本次 replace 中被重复使用，请为每个条目只保留一行。");
                }
            }
            else
            {
                id = NextId(ref nextId);
                usedIds.Add(id);
            }

            candidate.Add(new TodoItem
            {
                Id = id,
                Content = content,
                Status = status,
                ActiveForm = activeForm
            });
        }

        return BuildResult.Succeeded(new TodoState
        {
            Revision = current.Revision,
            UpdatedAt = current.UpdatedAt,
            NextId = nextId,
            Todos = candidate
        }, unknownStatuses);
    }

    /// <summary>merge：只按 id 或原文 content 更新已有项状态，不新增/改名/重排。</summary>
    private static BuildResult BuildMerge(TodoState current, IReadOnlyList<TodoItem> changes, bool removeCompleted)
    {
        var unknownStatuses = new List<string>();
        var working = current.Todos.Select(existing => existing.Clone()).ToList();
        var touched = new HashSet<string>(StringComparer.Ordinal);

        foreach (var item in changes)
        {
            if (item is null)
            {
                return BuildResult.Failed("merge 的每一项必须带 id 或与已有条目一致的 content。");
            }

            var requestedId = TextOrNull(item.Id);
            var hasContent = !string.IsNullOrWhiteSpace(item.Content);
            var key = hasContent ? TodoContentNormalizer.NormalizeKey(item.Content) : string.Empty;

            if (string.IsNullOrEmpty(requestedId) && string.IsNullOrEmpty(key))
            {
                return BuildResult.Failed(
                    "merge 的每一项必须带 id 或与已有条目一致的 content；新增条目请用 replace 提交完整清单。");
            }

            TodoItem? target;
            if (!string.IsNullOrEmpty(requestedId))
            {
                target = working.FirstOrDefault(existing =>
                    string.Equals(existing.Id, requestedId, StringComparison.Ordinal));
                if (target is null)
                {
                    return MergeFailed(current, $"merge 未找到 id「{requestedId}」对应的待办项");
                }

                if (!string.IsNullOrEmpty(key)
                    && !string.Equals(
                        TodoContentNormalizer.NormalizeKey(target.Content), key, StringComparison.OrdinalIgnoreCase))
                {
                    return MergeFailed(current, $"merge 不能修改待办内容（id「{requestedId}」当前内容为「{target.Content}」）");
                }
            }
            else
            {
                var matches = working
                    .Where(existing => string.Equals(
                        TodoContentNormalizer.NormalizeKey(existing.Content), key, StringComparison.OrdinalIgnoreCase))
                    .ToList();
                if (matches.Count == 0)
                {
                    return MergeFailed(current, $"merge 未找到与「{item.Content.Trim()}」匹配的待办项");
                }
                if (matches.Count > 1)
                {
                    return MergeFailed(current, $"「{item.Content.Trim()}」匹配到多条待办项，请改用 id");
                }
                target = matches[0];
            }

            if (!touched.Add(target.Id!))
            {
                return BuildResult.Failed($"merge 中待办项 [id={target.Id}] 出现了多次，请合并为一次更新。");
            }

            var status = ParseStatus(item.Status, unknownStatuses);
            target.Status = status;
            target.ActiveForm = status == StatusInProgress ? TextOrNull(item.ActiveForm) : null;
        }

        if (removeCompleted)
        {
            working.RemoveAll(existing => existing.Status == StatusCompleted);
        }

        return BuildResult.Succeeded(new TodoState
        {
            Revision = current.Revision,
            UpdatedAt = current.UpdatedAt,
            NextId = current.NextId,
            Todos = working
        }, unknownStatuses);
    }

    private static BuildResult MergeFailed(TodoState current, string reason)
    {
        var builder = new StringBuilder();
        builder.Append(reason).Append("。merge 只能按 id 或原文 content 更新已有项的状态，不会新增/改名/重排。");
        builder.AppendLine();
        builder.AppendLine("当前清单：");
        builder.Append(CurrentListing(current.Todos));
        builder.Append("更新已有项状态用 merge（带 id 或原文 content）；新增/改名/删除/重排，或用户已改变方向/改做新任务，请用 replace 提交新的完整清单（未保留的旧项会被移除）；放弃旧计划用 replace 空数组清空；当前清单为空时新增只能用 replace。");
        return BuildResult.Failed(builder.ToString());
    }

    private static string CurrentListing(IReadOnlyList<TodoItem> todos)
    {
        if (todos.Count == 0)
        {
            return "（空）\n";
        }

        var builder = new StringBuilder();
        foreach (var item in todos)
        {
            builder.Append("- [").Append(item.Id).Append("] ").Append(item.Content)
                .Append(" (").Append(ParseStatus(item.Status, null)).Append(')').AppendLine();
        }
        return builder.ToString();
    }

    private static string RenderList(TodoState state)
    {
        var todos = state.Todos;
        if (todos.Count == 0)
        {
            return "待办清单为空。";
        }

        var completed = todos.Count(item => item.Status == StatusCompleted);
        var builder = new StringBuilder();
        builder.Append("待办清单（").Append(completed).Append('/').Append(todos.Count).Append(" 已完成）：");
        foreach (var item in todos)
        {
            builder.AppendLine();
            builder.Append("- [").Append(item.Id).Append("] ");
            builder.Append(item.Status switch
            {
                StatusCompleted => "[x] ",
                StatusInProgress => "[~] ",
                _ => "[ ] ",
            });
            builder.Append(item.Content);
            if (item.Status == StatusInProgress && !string.IsNullOrWhiteSpace(item.ActiveForm))
            {
                builder.Append("（").Append(item.ActiveForm).Append('）');
            }
        }
        return builder.ToString();
    }

    private static string BuildUnknownStatusNote(IReadOnlyList<string>? unknownStatuses)
    {
        if (unknownStatuses is null || unknownStatuses.Count == 0)
        {
            return string.Empty;
        }

        return "\n注意：以下状态值无法识别，已按 pending 处理："
            + string.Join("、", unknownStatuses.Distinct(StringComparer.OrdinalIgnoreCase))
            + "。";
    }

    /// <summary>语义指纹：顺序 + (id, content, status, in_progress ? activeForm : null)。</summary>
    private static string Fingerprint(IReadOnlyList<TodoItem> items)
    {
        var builder = new StringBuilder();
        foreach (var item in items)
        {
            builder.Append(item.Id).Append('\u001f')
                .Append(item.Content).Append('\u001f')
                .Append(item.Status).Append('\u001f')
                .Append(item.Status == StatusInProgress ? item.ActiveForm ?? string.Empty : string.Empty)
                .Append('\u001e');
        }
        return builder.ToString();
    }

    private static string NextId(ref int nextId)
    {
        nextId = Math.Max(nextId, 0) + 1;
        return "t" + nextId;
    }

    private string ScopeKey()
    {
        var key = _scopeKeyProvider?.Invoke();
        return string.IsNullOrWhiteSpace(key) ? string.Empty : key;
    }

    private static string ParseStatus(string? status, List<string>? unknownStatuses)
    {
        if (!string.IsNullOrWhiteSpace(status) && !IsKnownStatus(status))
        {
            unknownStatuses?.Add(status.Trim());
        }

        return status?.Trim().ToLowerInvariant() switch
        {
            StatusCompleted or "done" or "complete" => StatusCompleted,
            StatusInProgress or "in-progress" or "inprogress" or "doing" => StatusInProgress,
            _ => StatusPending,
        };
    }

    private static bool IsKnownStatus(string status)
        => status.Trim().ToLowerInvariant() is
            StatusPending or StatusInProgress or StatusCompleted
            or "done" or "complete" or "in-progress" or "inprogress" or "doing" or "todo";

    private static string? TextOrNull(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>候选状态构建结果。</summary>
    private sealed class BuildResult
    {
        public bool Success { get; private init; }
        public TodoState? State { get; private init; }
        public string? Error { get; private init; }
        public IReadOnlyList<string>? UnknownStatuses { get; private init; }

        public static BuildResult Succeeded(TodoState state, List<string> unknownStatuses)
            => new() { Success = true, State = state, UnknownStatuses = unknownStatuses };

        public static BuildResult Failed(string error)
            => new() { Success = false, Error = error };
    }
}
