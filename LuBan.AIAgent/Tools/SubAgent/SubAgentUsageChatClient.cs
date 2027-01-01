/****************************************************************************
*Copyright @ yswenli All Rights Reserved.
*CLR版本：.net10.0
*命名空间：LuBan.AIAgent.Tools.SubAgent
*文件名：SubAgentUsageChatClient
*描述：子智能体用量采集装饰器：捕获每次模型调用的 UsageContent 并回传回合级 TurnMetrics
*****************************************************************************/

namespace LuBan.AIAgent.Tools.SubAgent;

/// <summary>
/// 子智能体用量采集装饰器。
/// </summary>
/// <remarks>
/// 子智能体不经过 <see cref="Hosting.AgentHost"/>，其流式更新中的 <see cref="UsageContent"/>
/// 不会被回合采集器看到。该类包在子智能体客户端链的内层（FunctionInvokingChatClient 之内），
/// 按与主智能体相同的口径（每个返回用量明细的模型往返计一次请求）累计 token 用量，
/// 并在每次调用结束时上报到回合级 <see cref="Hosting.TurnMetrics"/>：既并入本轮合计，也保留该子智能体的明细。
/// </remarks>
internal sealed class SubAgentUsageChatClient : DelegatingChatClient
{
    private readonly Hosting.TurnMetrics? _metrics;
    private readonly long _turnVersion;
    private readonly DateTime _turnStartedAt;
    private readonly ISubAgentUsageRecorder? _ledger;
    private readonly string? _callId;
    private readonly string? _name;
    private readonly string _runKey = Guid.NewGuid().ToString("N");
    private readonly object _gate = new();

    private long _inputTokens;
    private long _cachedInputTokens;
    private long _reasoningTokens;
    private long _outputTokens;
    private long _totalTokens;
    private int _requestCount;

    /// <summary>创建装饰器。</summary>
    /// <param name="inner">被包装的聊天客户端。</param>
    /// <param name="metrics">回合级用量采集器；为 null 时不采集。</param>
    /// <param name="callId">派发该子智能体的 TaskSubAgent 调用标识（编排子智能体为节点标识）。</param>
    /// <param name="name">子智能体任务名称（TaskSubAgent 的 description）。</param>
    /// <param name="ledger">
    /// 子智能体用量台账；非 null 时每次上报同步写台账（累计值整体替换），
    /// 崩溃/收口强杀后已完成的轮次仍可查，不再只依赖回合收尾快照。
    /// </param>
    public SubAgentUsageChatClient(
        IChatClient inner,
        Hosting.TurnMetrics? metrics,
        string? callId,
        string? name,
        ISubAgentUsageRecorder? ledger = null)
        : base(inner)
    {
        _metrics = metrics;
        _turnVersion = metrics?.TurnVersion ?? 0;
        _turnStartedAt = metrics?.TurnStartedAt ?? DateTime.MinValue;
        _ledger = ledger;
        _callId = callId;
        _name = name;
    }

    /// <inheritdoc />
    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var response = await base.GetResponseAsync(messages, options, cancellationToken).ConfigureAwait(false);
        if (response?.Usage is { } usage)
        {
            Record(usage);
        }
        else if (response?.Messages is { } messagesResponse)
        {
            foreach (var message in messagesResponse)
            {
                foreach (var content in message.Contents)
                {
                    if (content is UsageContent usageContent) Record(usageContent.Details);
                }
            }
        }
        Report();
        return response!;
    }

    /// <inheritdoc />
    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        try
        {
            await foreach (var update in base
                               .GetStreamingResponseAsync(messages, options, cancellationToken)
                               .ConfigureAwait(false))
            {
                if (update.Contents is { } contents)
                {
                    foreach (var content in contents)
                    {
                        if (content is UsageContent usage) Record(usage.Details);
                    }
                }
                yield return update;
            }
        }
        finally
        {
            // 正常结束、取消、上游异常都要把已产生的用量上报，避免子智能体部分消耗丢失
            Report();
        }
    }

    /// <summary>累计一次模型调用返回的用量明细（每个非空用量按一次请求计数）。</summary>
    private void Record(UsageDetails? details)
    {
        if (details is null) return;

        lock (_gate)
        {
            var input = details.InputTokenCount ?? 0;
            var output = details.OutputTokenCount ?? 0;
            _inputTokens += input;
            _cachedInputTokens += details.CachedInputTokenCount ?? 0;
            _reasoningTokens += details.ReasoningTokenCount ?? 0;
            _outputTokens += output;
            _totalTokens += details.TotalTokenCount ?? (input + output);
            _requestCount++;
        }
    }

    /// <summary>把当前累计用量上报到回合采集器（幂等，重复上报按增量合并）。</summary>
    private void Report()
    {
        SubAgentUsageDetails snapshot;
        lock (_gate)
        {
            // 尚未收到任何用量明细时不上报，避免给失败的子智能体留下全 0 明细行
            if (_requestCount == 0) return;
            snapshot = new SubAgentUsageDetails(
                _callId,
                _name,
                (int)_inputTokens,
                (int)_cachedInputTokens,
                (int)_reasoningTokens,
                (int)_outputTokens,
                (int)_totalTokens,
                _requestCount);
        }

        _metrics?.RecordSubAgentUsage(_turnVersion, _runKey, snapshot);
        WriteLedger(snapshot);
    }

    /// <summary>把累计快照写入台账；失败只记日志，不得打断模型调用链。</summary>
    /// <remarks>
    /// 台账与回合采集器并行记账：采集器服务回合内聚合与落库快照，台账服务崩溃/
    /// 收口强杀后的可查询性。写台账走 fire-and-forget，会话归属由实现方从回合作用域解析。
    /// </remarks>
    private void WriteLedger(SubAgentUsageDetails snapshot)
    {
        var ledger = _ledger;
        if (ledger is null) return;

        var record = new SubAgentUsageRecord(
            snapshot.CallId,
            snapshot.Name,
            _turnStartedAt,
            snapshot.InputTokens,
            snapshot.CachedInputTokens,
            snapshot.ReasoningTokens,
            snapshot.OutputTokens,
            snapshot.TotalTokens,
            snapshot.RequestCount);
        _ = Task.Run(async () =>
        {
            try
            {
                await ledger.RecordAsync(record).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Logger.Warn($"子智能体用量台账写入失败: {ex.Message}");
            }
        });
    }
}
