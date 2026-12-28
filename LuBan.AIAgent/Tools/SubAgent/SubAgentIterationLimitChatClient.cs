/****************************************************************************
*Copyright @ yswenli All Rights Reserved.
*CLR版本：.net10.0
*机器名称：WALLE
*命名空间：LuBan.AIAgent.Tools.SubAgent
*文件名：SubAgentIterationLimitChatClient
*描述：子智能体模型调用轮次预算守卫
*****************************************************************************/

namespace LuBan.AIAgent.Tools.SubAgent;

/// <summary>
/// 子智能体达到模型调用轮次上限时抛出的异常（由 TaskSubAgent 转成可读失败结果）。
/// </summary>
internal sealed class SubAgentBudgetExceededException(int maxIterations)
    : Exception($"子智能体已达到最大模型调用轮次（{maxIterations} 轮），已中止。请缩小任务范围、拆分任务，或直接在主会话中处理。")
{
    /// <summary>触发上限的轮次数。</summary>
    public int MaxIterations { get; } = maxIterations;
}

/// <summary>
/// 子智能体模型调用次数守卫：每次向上游发起模型调用前计数，超过预算立即抛出
/// <see cref="SubAgentBudgetExceededException"/>。不能只依赖 FunctionInvokingChatClient
/// 的静默停止，否则达到上限时可能把没有正文的结果当成正常完成。
/// </summary>
internal sealed class SubAgentIterationLimitChatClient(IChatClient inner, int maxIterations)
    : DelegatingChatClient(inner)
{
    private int _calls;

    private void EnsureBudget()
    {
        if (Interlocked.Increment(ref _calls) > Math.Max(1, maxIterations))
        {
            throw new SubAgentBudgetExceededException(maxIterations);
        }
    }

    /// <inheritdoc />
    public override Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        EnsureBudget();
        return base.GetResponseAsync(messages, options, cancellationToken);
    }

    /// <inheritdoc />
    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        EnsureBudget();
        await foreach (var update in base.GetStreamingResponseAsync(messages, options, cancellationToken).ConfigureAwait(false))
        {
            yield return update;
        }
    }
}
