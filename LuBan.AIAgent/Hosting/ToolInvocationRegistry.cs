/****************************************************************************
  _           ____                ______                     __          __        _
 | |         |  _ \              |  ____|                    \ \        / /       | |
 | |    _   _| |_) | __ _ _ __   | |__ _ __ __ _ _ __ ___   __\ \  /\  / /__  _ __| | __
 | |   | | | |  _ < / _` | '_ \  |  __| '__/ _` | '_ ` _ \ / _ \ \/  \/ / _ \| '__| |/ /
 | |___| |_| | |_) | (_| | | | |_| |  | | | (_| | | | | | |  __/\  /\  / (_) | |  |   <
 |______\__,_|____/ \__,_|_| |_(_)_|  |_|  \__,_|_| |_| |_|\___| \/  \/ \___/|_|  |_|\_\
*Copyright @ yswenli All Rights Reserved.
*CLR版本： .net10.0
*命名空间：LuBan.AIAgent.Hosting
*文件名： ToolInvocationRegistry
*描述：工具调用登记表：按「会话 + 调用标识」登记可单独取消的令牌，供宿主停止单个工具
*
*****************************************************************************/

namespace LuBan.AIAgent.Hosting;

/// <summary>
/// 工具调用登记表。
/// </summary>
/// <remarks>
/// <para>
/// 单例：会话运行作用域只是解析入口，登记的内容跨作用域一致；
/// 宿主（Web/CLI/Codex）在另一个作用域里停止工具，必须命中同一份表。
/// </para>
/// <para>
/// 键是「会话标识 + 调用标识」复合键：部分 OpenAI 兼容端点按请求返回
/// <c>call_0</c>/<c>call_1</c> 这类序号型标识，单用 <c>callId</c> 做全局键会让两个会话撞车，
/// 停止请求就会取消到别的会话正在跑的工具。加上会话前缀后，跨会话停止在登记表这一层被挡住。
/// </para>
/// <para>
/// 只登记、不执行：真正的调用仍在 <c>FunctionInvokingChatClient</c> 的内层委托里，
/// 这里提供的是「另外一处的取消入口」。
/// </para>
/// </remarks>
public sealed class ToolInvocationRegistry
{
    /// <summary>复合键分隔符（不可能出现在会话标识与调用标识里）。</summary>
    private const char KeySeparator = '\u001F';

    /// <summary>一次在跑的工具调用。</summary>
    private sealed class Entry
    {
        /// <summary>与外层回合令牌联动的取消源；只取消它不影响整轮。</summary>
        public required CancellationTokenSource Cts { get; init; }

        /// <summary>工具名（诊断用）。</summary>
        public required string ToolName { get; init; }
    }

    private readonly ConcurrentDictionary<string, Entry> _entries = new(StringComparer.Ordinal);

    /// <summary>
    /// 当前工具调用标识（异步上下文传递）。
    /// </summary>
    /// <remarks>
    /// 确认回调在工具内部同步链路上发起，宿主据此把 <c>callId</c> 带回 <c>tool.confirm</c> 帧，
    /// UI 才能把「等待人工确认」的时间从该次调用的执行时长里扣掉。
    /// </remarks>
    private static readonly AsyncLocal<string?> _currentCallId = new();

    /// <summary>
    /// 当前工具对外暴露的名称（AIFunction.Name），与确认回调收到的内部方法名区分。
    /// </summary>
    private static readonly AsyncLocal<string?> _currentToolName = new();

    /// <summary>当前正在执行的工具调用标识；不在工具内时为 <c>null</c>。</summary>
    public static string? CurrentCallId
    {
        get => _currentCallId.Value;
        set => _currentCallId.Value = value;
    }

    /// <summary>当前工具对外暴露的名称；不在工具内时为 <c>null</c>。</summary>
    public static string? CurrentToolName
    {
        get => _currentToolName.Value;
        set => _currentToolName.Value = value;
    }

    /// <summary>在跑的工具调用数（诊断用）。</summary>
    public int RunningCount => _entries.Count;

    /// <summary>
    /// 登记一次工具调用。
    /// </summary>
    /// <param name="sessionId">会话标识；为空时退化为仅按调用标识登记。</param>
    /// <param name="callId">调用标识（取自模型返回的 <c>FunctionCallContent.CallId</c>）。</param>
    /// <param name="toolName">工具名。</param>
    /// <param name="cts">与回合令牌联动的取消源。</param>
    /// <returns>登记成功返回 true；标识为空或已被占用返回 false。</returns>
    public bool TryRegister(string? sessionId, string callId, string toolName, CancellationTokenSource cts)
    {
        if (string.IsNullOrEmpty(callId) || cts is null)
        {
            return false;
        }

        return _entries.TryAdd(
            ComposeKey(sessionId, callId),
            new Entry { Cts = cts, ToolName = toolName ?? "" });
    }

    /// <summary>注销一次工具调用（调用结束/异常结束都要调）。</summary>
    /// <param name="sessionId">会话标识。</param>
    /// <param name="callId">调用标识。</param>
    public void Release(string? sessionId, string callId)
    {
        if (!string.IsNullOrEmpty(callId))
        {
            _entries.TryRemove(ComposeKey(sessionId, callId), out _);
        }
    }

    /// <summary>
    /// 取消指定的工具调用。
    /// </summary>
    /// <param name="sessionId">会话标识。</param>
    /// <param name="callId">调用标识。</param>
    /// <returns>确有在跑的调用被取消时返回 true。</returns>
    public bool TryCancel(string? sessionId, string callId)
    {
        if (string.IsNullOrEmpty(callId)
            || !_entries.TryGetValue(ComposeKey(sessionId, callId), out var entry))
        {
            return false;
        }

        try
        {
            entry.Cts.Cancel();
            return true;
        }
        catch (ObjectDisposedException)
        {
            // 刚好收尾并释放：取消已无意义，按未命中处理
            return false;
        }
    }

    /// <summary>指定调用是否在跑。</summary>
    /// <param name="sessionId">会话标识。</param>
    /// <param name="callId">调用标识。</param>
    /// <returns>在跑返回 true。</returns>
    public bool IsRunning(string? sessionId, string callId)
        => !string.IsNullOrEmpty(callId) && _entries.ContainsKey(ComposeKey(sessionId, callId));

    /// <summary>拼「会话 + 调用标识」复合键；无会话标识时退化为调用标识。</summary>
    private static string ComposeKey(string? sessionId, string callId)
        => string.IsNullOrEmpty(sessionId) ? callId : $"{sessionId}{KeySeparator}{callId}";
}