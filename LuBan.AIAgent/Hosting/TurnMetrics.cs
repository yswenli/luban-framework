/****************************************************************************
  _           ____                ______                     __          __        _
 | |         |  _ \              |  ____|                    \ \        / /       | |
 | |    _   _| |_) | __ _ _ __   | |__ _ __ __ _ _ __ ___   __\ \  /\  / /__  _ __| | __
 | |   | | | |  _ < / _` | '_ \  |  __| '__/ _` | '_ ` _ \ / _ \\ \/  \/ / _ \| '__| |/ /
 | |___| |_| | |_) | (_| | | | |_| |  | | | (_| | | | | | |  __/ \  /\  / (_) | |  |   <
 |______\__,_|____/ \__,_|_| |_(_)_|  |_|  \__,_|_| |_| |_|\___| \/  \/ \___/|_|  |_|\_\
*Copyright @ yswenli All Rights Reserved.
*CLR版本： .net10.0
*命名空间：LuBan.AIAgent.Hosting
*描述：单回合用量与耗时采集
*
*****************************************************************************/
namespace LuBan.AIAgent.Hosting;

/// <summary>
/// 单回合（一次用户输入到助手回复完成）的用量与耗时采集器。
/// </summary>
/// <remarks>
/// 会话级 scope 内注册，由 <see cref="AgentHost"/> 在回合开始/流式过程中写入，
/// 由 <c>SessionChatHistoryProvider</c> 在落库时读取，用于给助手消息写入真实 token 用量与耗时。
/// 同一会话的回合串行执行（见 <see cref="SessionRuntime"/>），故单实例复用不会串扰。
/// </remarks>
public sealed class TurnMetrics
{
    private readonly object _gate = new();
    private long _startTimestamp;
    private long _elapsedMs;
    private long _inputTokens;
    private long _cachedInputTokens;
    private long _reasoningTokens;
    private long _outputTokens;
    private long _totalTokens;
    private long _lastInputTokens;
    private long _requestCount;
    private bool _hasUsage;

    /// <summary>回合序号：每次 BeginTurn 递增，用于丢弃上一回合迟到子智能体的上报。</summary>
    private long _turnVersion;

    /// <summary>本轮开始时刻（BeginTurn 落定）；子智能体用量台账据此做回合归属。</summary>
    private DateTime _turnStartedAt = DateTime.MinValue;

    /// <summary>本轮各子智能体的用量明细，按运行标识去重（同为 TaskSubAgent 派发时运行标识唯一）。</summary>
    private readonly Dictionary<string, SubAgentUsageDetails> _subAgents = new(StringComparer.Ordinal);

    /// <summary>子智能体明细的首次出现顺序，保证界面上按派发顺序展示。</summary>
    private readonly List<string> _subAgentOrder = [];

    /// <summary>当前思考区间起点；<see cref="DateTimeOffset.MinValue"/> 表示没有进行中的思考区间。</summary>
    private DateTimeOffset _thinkingStartedAt = DateTimeOffset.MinValue;

    /// <summary>当前思考区间内最后一帧增量的时刻。</summary>
    private DateTimeOffset _thinkingLastAt = DateTimeOffset.MinValue;

    /// <summary>按发生顺序落定的思考区间耗时（毫秒）。</summary>
    private readonly List<int> _thinkingDurationsMs = [];

    /// <summary>工具调用起点，按调用标识记录。</summary>
    private readonly Dictionary<string, DateTimeOffset> _toolStartedAt = new(StringComparer.Ordinal);

    /// <summary>工具调用耗时（毫秒），按调用标识记录；同一调用重试时以最后一次为准。</summary>
    private readonly Dictionary<string, int> _toolDurationsMs = new(StringComparer.Ordinal);

    /// <summary>工具调用结果（状态 + 失败原因），按调用标识记录。</summary>
    private readonly Dictionary<string, ToolCallOutcome> _toolOutcomes = new(StringComparer.Ordinal);

    /// <summary>工具调用结果状态常量：成功。</summary>
    public const string ToolStatusDone = "done";

    /// <summary>工具调用结果状态常量：失败。</summary>
    public const string ToolStatusFailed = "failed";

    /// <summary>工具调用结果状态常量：被用户停止/拒绝。</summary>
    public const string ToolStatusCancelled = "cancelled";

    /// <summary>工具调用结果状态常量：Plan 模式下仅记录、未执行。</summary>
    public const string ToolStatusSkipped = "skipped";

    /// <summary>失败原因在落库前的截断长度。</summary>
    private const int MaxToolErrorChars = 200;

    /// <summary>是否为取消（用户中断）结束：取消时耗时照记，但用量可能不完整。</summary>
    public bool IsCancelled { get; private set; }

    /// <summary>开始新一轮：重置用量并记录起点。</summary>
    public void BeginTurn()
    {
        lock (_gate)
        {
            _startTimestamp = Stopwatch.GetTimestamp();
            _elapsedMs = 0;
            _inputTokens = 0;
            _cachedInputTokens = 0;
            _reasoningTokens = 0;
            _outputTokens = 0;
            _totalTokens = 0;
            _lastInputTokens = 0;
            _requestCount = 0;
            _hasUsage = false;
            _turnVersion++;
            _turnStartedAt = DateTime.Now;
            _subAgents.Clear();
            _subAgentOrder.Clear();
            IsCancelled = false;
            _thinkingStartedAt = DateTimeOffset.MinValue;
            _thinkingLastAt = DateTimeOffset.MinValue;
            _thinkingDurationsMs.Clear();
            _toolStartedAt.Clear();
            _toolDurationsMs.Clear();
            _toolOutcomes.Clear();
        }
    }

    /// <summary>
    /// 记录一次 LLM 往返的用量。
    /// </summary>
    /// <param name="details">用量明细；整体为 null 时忽略。</param>
    /// <remarks>
    /// 一轮应答可能包含多次 LLM 往返（工具调用使上下文循环），故为累加而非覆盖。
    /// 优先采用 <see cref="UsageDetails.TotalTokenCount"/>；缺失时用输入+输出之和。
    /// </remarks>
    public void RecordUsage(UsageDetails? details)
    {
        if (details is null) return;

        lock (_gate)
        {
            var input = details.InputTokenCount ?? 0;
            var output = details.OutputTokenCount ?? 0;
            var total = details.TotalTokenCount ?? (input + output);
            var cachedInput = details.CachedInputTokenCount ?? 0;
            var reasoning = details.ReasoningTokenCount ?? 0;

            _inputTokens += input;
            _cachedInputTokens += cachedInput;
            _reasoningTokens += reasoning;
            _outputTokens += output;
            _totalTokens += total;
            // 当前上下文 = 最近一次请求的输入；不是本轮累计，也不是会话累计。
            // 工具循环里每次往返都会重发完整上下文，只有最后一次的 input 代表当前占用。
            _lastInputTokens = input;
            _requestCount++;
            if (total > 0 || input > 0 || output > 0) _hasUsage = true;
        }
    }

    /// <summary>当前回合序号；子智能体创建时记录该值，上报时用于校验是否仍属同一回合。</summary>
    public long TurnVersion
    {
        get { lock (_gate) return _turnVersion; }
    }

    /// <summary>本轮开始时刻（BeginTurn 落定）；未 BeginTurn 时为 MinValue。子智能体用量台账的回合归属键。</summary>
    public DateTime TurnStartedAt
    {
        get { lock (_gate) return _turnStartedAt; }
    }

    /// <summary>
    /// 上报一次子智能体任务的累计用量：既并入本轮合计（输入/缓存/思考/输出/合计/请求次数），
    /// 也记录子智能体明细；同一运行标识重复上报时按增量合并。
    /// </summary>
    /// <param name="turnVersion">子智能体创建时取得的回合序号；与当前回合不一致则丢弃。</param>
    /// <param name="runKey">本次子智能体运行的唯一标识。</param>
    /// <param name="usage">该子智能体当前的累计用量。</param>
    /// <remarks>
    /// 不改写 <see cref="_lastInputTokens"/>：当前上下文占用仍取自主智能体最近一次请求。
    /// </remarks>
    public void RecordSubAgentUsage(long turnVersion, string runKey, SubAgentUsageDetails usage)
    {
        if (string.IsNullOrEmpty(runKey) || usage is null) return;

        lock (_gate)
        {
            if (turnVersion != _turnVersion) return;

            _subAgents.TryGetValue(runKey, out var previous);
            var previousInput = previous?.InputTokens ?? 0;
            var previousCached = previous?.CachedInputTokens ?? 0;
            var previousReasoning = previous?.ReasoningTokens ?? 0;
            var previousOutput = previous?.OutputTokens ?? 0;
            var previousTotal = previous?.TotalTokens ?? 0;
            var previousRequests = previous?.RequestCount ?? 0;

            _inputTokens += usage.InputTokens - previousInput;
            _cachedInputTokens += usage.CachedInputTokens - previousCached;
            _reasoningTokens += usage.ReasoningTokens - previousReasoning;
            _outputTokens += usage.OutputTokens - previousOutput;
            _totalTokens += usage.TotalTokens - previousTotal;
            _requestCount += usage.RequestCount - previousRequests;
            if (usage.TotalTokens > 0 || usage.InputTokens > 0 || usage.OutputTokens > 0) _hasUsage = true;

            if (previous is null) _subAgentOrder.Add(runKey);
            _subAgents[runKey] = usage;
        }
    }

    /// <summary>本轮已上报的子智能体用量明细（按首次出现顺序）；无子智能体时返回空集合。</summary>
    public IReadOnlyList<SubAgentUsageDetails> SubAgentUsages
    {
        get
        {
            lock (_gate)
            {
                if (_subAgentOrder.Count == 0) return Array.Empty<SubAgentUsageDetails>();
                var list = new List<SubAgentUsageDetails>(_subAgentOrder.Count);
                foreach (var key in _subAgentOrder)
                {
                    if (_subAgents.TryGetValue(key, out var usage)) list.Add(usage);
                }
                return list;
            }
        }
    }

    /// <summary>结束本轮计时并落定耗时。</summary>
    /// <param name="cancelled">是否因取消而结束。</param>
    public void EndTurn(bool cancelled = false)
    {
        lock (_gate)
        {
            // 回合以思考收尾时，先落定这段思考的耗时
            CloseThinkingLocked();

            // 只在尚未落定（EndTurn 被重复调用/未 BeginTurn）时计算，避免把落库回调耗时算进去
            if (_elapsedMs == 0 && _startTimestamp != 0)
                _elapsedMs = (long)Stopwatch.GetElapsedTime(_startTimestamp).TotalMilliseconds;
            IsCancelled = cancelled;
        }
    }

    /// <summary>记录一帧思考增量：首帧开启区间，后续帧刷新末帧时刻。</summary>
    /// <param name="at">该帧的产生时刻。</param>
    public void RecordThinking(DateTimeOffset at)
    {
        lock (_gate)
        {
            if (_thinkingStartedAt == DateTimeOffset.MinValue)
                _thinkingStartedAt = at;
            _thinkingLastAt = at;
        }
    }

    /// <summary>结束当前思考区间（遇到正文、工具调用或回合结束）；无进行中的区间时无副作用。</summary>
    public void EndThinking()
    {
        lock (_gate)
        {
            CloseThinkingLocked();
        }
    }

    /// <summary>记录工具调用开始时刻。</summary>
    /// <param name="callId">调用标识。</param>
    /// <param name="at">开始时刻。</param>
    public void RecordToolStart(string callId, DateTimeOffset at)
    {
        if (string.IsNullOrEmpty(callId)) return;

        lock (_gate)
        {
            _toolStartedAt[callId] = at;
        }
    }

    /// <summary>记录工具调用结束时刻并落定耗时；没有对应开始记录时忽略。</summary>
    /// <param name="callId">调用标识。</param>
    /// <param name="at">结束时刻。</param>
    public void RecordToolEnd(string callId, DateTimeOffset at)
    {
        if (string.IsNullOrEmpty(callId)) return;

        lock (_gate)
        {
            if (!_toolStartedAt.Remove(callId, out var startedAt)) return;
            _toolDurationsMs[callId] = (int)Math.Max(0, (at - startedAt).TotalMilliseconds);
        }
    }

    /// <summary>本轮按发生顺序落定的思考区间耗时（毫秒）。</summary>
    /// <remarks>
    /// 还包含尚未落定的末段：回合以思考收尾时，历史提供者读到的时刻往往早于 <see cref="EndTurn"/>，
    /// 不补这一段就会丢掉最后一个思考块的耗时。
    /// </remarks>
    public IReadOnlyList<int> ThinkingDurationsMs
    {
        get
        {
            lock (_gate)
            {
                var durations = new List<int>(_thinkingDurationsMs);
                if (_thinkingStartedAt != DateTimeOffset.MinValue)
                    durations.Add((int)Math.Max(0, (_thinkingLastAt - _thinkingStartedAt).TotalMilliseconds));
                return durations;
            }
        }
    }

    /// <summary>取指定工具调用的耗时（毫秒）；未落定或没有记录时返回 <c>null</c>。</summary>
    /// <param name="callId">调用标识。</param>
    public int? GetToolDurationMs(string callId)
    {
        if (string.IsNullOrEmpty(callId)) return null;

        lock (_gate)
        {
            return _toolDurationsMs.TryGetValue(callId, out var ms) ? ms : null;
        }
    }

    /// <summary>记录工具调用的结果状态（成功 / 失败 / 被停止）；同一调用重试时以最后一次为准。</summary>
    /// <param name="callId">调用标识。</param>
    /// <param name="status">状态，取值见 <see cref="ToolStatusDone"/> / <see cref="ToolStatusFailed"/> / <see cref="ToolStatusCancelled"/>。</param>
    /// <param name="error">失败原因；成功时为空。</param>
    public void RecordToolOutcome(string callId, string status, string? error = null)
    {
        if (string.IsNullOrEmpty(callId)) return;

        var normalizedStatus = status is ToolStatusFailed or ToolStatusCancelled or ToolStatusSkipped
            ? status
            : ToolStatusDone;
        var boundedError = normalizedStatus == ToolStatusDone
            ? null
            : Truncate(error ?? "", MaxToolErrorChars);

        lock (_gate)
        {
            _toolOutcomes[callId] = new ToolCallOutcome(normalizedStatus, boundedError);
        }
    }

    /// <summary>取指定工具调用的结果；未记录（如落库早于结果帧）时返回 <c>null</c>。</summary>
    /// <param name="callId">调用标识。</param>
    public ToolCallOutcome? GetToolOutcome(string callId)
    {
        if (string.IsNullOrEmpty(callId)) return null;

        lock (_gate)
        {
            return _toolOutcomes.TryGetValue(callId, out var outcome) ? outcome : null;
        }
    }

    private static string? Truncate(string value, int maxLength)
        => value.Length <= maxLength ? value : value[..maxLength] + "…";

    /// <summary>落定进行中的思考区间；调用方需持有 <see cref="_gate"/>。</summary>
    private void CloseThinkingLocked()
    {
        if (_thinkingStartedAt == DateTimeOffset.MinValue) return;

        _thinkingDurationsMs.Add((int)Math.Max(0, (_thinkingLastAt - _thinkingStartedAt).TotalMilliseconds));
        _thinkingStartedAt = DateTimeOffset.MinValue;
        _thinkingLastAt = DateTimeOffset.MinValue;
    }

    /// <summary>本轮是否采集到了真实用量。</summary>
    public bool HasUsage
    {
        get { lock (_gate) return _hasUsage; }
    }

    /// <summary>本轮累计输入 token；未采集到用量时为 0。</summary>
    public long InputTokens
    {
        get { lock (_gate) return _inputTokens; }
    }

    /// <summary>本轮累计输入中命中供应商缓存的 token；未采集到时为 0。</summary>
    public long CachedInputTokens
    {
        get { lock (_gate) return _cachedInputTokens; }
    }

    /// <summary>本轮累计思考（reasoning）token；未采集到时为 0。</summary>
    public long ReasoningTokens
    {
        get { lock (_gate) return _reasoningTokens; }
    }

    /// <summary>本轮累计输出 token；未采集到用量时为 0。</summary>
    public long OutputTokens
    {
        get { lock (_gate) return _outputTokens; }
    }

    /// <summary>本轮累计总 token；未采集到用量时为 0。</summary>
    public long TotalTokens
    {
        get { lock (_gate) return _hasUsage ? _totalTokens : 0; }
    }

    /// <summary>最近一次 LLM 请求的输入 token（当前上下文占用）；未采集到时为 0。</summary>
    public long LastInputTokens
    {
        get { lock (_gate) return _lastInputTokens; }
    }

    /// <summary>本轮 LLM 请求次数（工具循环往返数）；未采集到用量时为 0。</summary>
    public int RequestCount
    {
        get { lock (_gate) return (int)_requestCount; }
    }

    /// <summary>本轮耗时（毫秒）；未采集到时为 0。</summary>
    public int ElapsedMs
    {
        get
        {
            lock (_gate)
            {
                // 兜底：调用方未显式 EndTurn（如异常路径）时按当前时刻计算
                if (_elapsedMs > 0) return (int)_elapsedMs;
                if (_startTimestamp == 0) return 0;
                return (int)Stopwatch.GetElapsedTime(_startTimestamp).TotalMilliseconds;
            }
        }
    }
}

/// <summary>
/// 一次工具调用的结果。
/// </summary>
/// <param name="Status">状态，取值见 <see cref="TurnMetrics.ToolStatusDone"/> / <see cref="TurnMetrics.ToolStatusFailed"/> / <see cref="TurnMetrics.ToolStatusCancelled"/>。</param>
/// <param name="Error">失败原因（已截断）；成功时为 <c>null</c>。</param>
public sealed record ToolCallOutcome(string Status, string? Error);