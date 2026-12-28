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
*命名空间：LuBan.AIAgent.Tools.SubAgent
*文件名： SubAgentTaskRunner
*版本号： V1.0.0.0
*唯一标识：c1e84a37-6f02-4bd9-8d55-0a7b9e2c4f61
*当前的用户域：WALLE
*创建人：yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/12/1
*描述：任务子智能体（TaskSubAgent）的执行器
*
*****************************************************************************/

using System.Text;

namespace LuBan.AIAgent.Tools.SubAgent;

/// <summary>
/// 一次子智能体派发请求。
/// </summary>
public sealed class TaskSubAgentRequest
{
    /// <summary>交给子智能体的任务描述（子智能体看不到父会话历史，需自包含）。</summary>
    public required string Prompt { get; init; }

    /// <summary>子智能体系统提示词（任务说明 + 工作区路径上下文）。</summary>
    public required string SystemPrompt { get; init; }

    /// <summary>子智能体使用的模型名（provider:model）；null 表示沿用默认模型。</summary>
    public string? ModelName { get; init; }

    /// <summary>子智能体可用的工具组。</summary>
    public IReadOnlyList<string> ToolGroups { get; init; } = [];

    /// <summary>派发该子智能体的 TaskSubAgent 工具调用标识；用于把活动归到界面上对应的那一行。</summary>
    public string CallId { get; init; } = "";

    /// <summary>本次子智能体任务允许的最大模型调用轮次；null 表示沿用宿主配置。</summary>
    public int? MaxIterations { get; init; }

    /// <summary>确认来源（任务子智能体标识与任务描述）；仅用于宿主确认 UI 标注。</summary>
    public ToolConfirmationOrigin? Origin { get; init; }
}

/// <summary>
/// 子智能体执行器抽象：<see cref="TaskToolGroup"/> 只依赖该接口，
/// 便于单测注入假执行器（真实实现见 <see cref="SubAgentTaskRunner"/>）。
/// </summary>
public interface ISubAgentTaskRunner
{
    /// <summary>
    /// 执行一次子智能体派发，返回子智能体的最终文本结果。
    /// </summary>
    /// <param name="request">派发请求。</param>
    /// <param name="cancellationToken">取消令牌；取消时连同子智能体在途工具调用一起中止。</param>
    /// <returns>子智能体最终文本（已去除首尾空白）。</returns>
    System.Threading.Tasks.Task<string> RunAsync(
        TaskSubAgentRequest request, CancellationToken cancellationToken = default);
}

/// <summary>
/// 基于 <see cref="LuBanAgentFactory.CreateSubAgentAsync"/> 的子智能体执行器。
/// </summary>
public sealed class SubAgentTaskRunner : ISubAgentTaskRunner
{
    private readonly LuBanAgentFactory _factory;
    private readonly ISubAgentActivitySink _activitySink;

    /// <summary>创建执行器。</summary>
    /// <param name="factory">LuBan Agent 工厂。</param>
    /// <param name="activitySink">子智能体活动出口；不展示活动的宿主传空实现。</param>
    public SubAgentTaskRunner(LuBanAgentFactory factory, ISubAgentActivitySink activitySink)
    {
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));
        _activitySink = activitySink ?? throw new ArgumentNullException(nameof(activitySink));
    }

    /// <inheritdoc />
    /// <remarks>
    /// 进入子智能体确认作用域（<c>allowAll: false</c>）：子智能体需要写文件时照常弹确认，
    /// 用户拒绝只让该次工具调用失败、不终止主智能体回合；授权仍按会话共享。
    /// 确认来源以任务子智能体标识传入（<c>Origin</c>），宿主确认框据此标注来源，不参与授权判定。
    /// 思考/正文/工具调用/工具结果同时上报到活动出口，宿主界面据此展示子智能体在做什么。
    /// </remarks>
    public async System.Threading.Tasks.Task<string> RunAsync(
        TaskSubAgentRequest request, CancellationToken cancellationToken = default)
    {
        var agent = await _factory.CreateSubAgentAsync(
            modelName: request.ModelName,
            toolGroups: request.ToolGroups,
            systemPrompt: request.SystemPrompt,
            cancellationToken: cancellationToken,
            maxIterations: request.MaxIterations,
            usageCallId: request.CallId,
            usageName: request.Origin?.Description).ConfigureAwait(false);

        var output = new StringBuilder();
        // 每次调用独立的上报器：同一个 runner 会被并发的 TaskSubAgent 调用共用，状态不能挂在实例上
        var reporter = new ActivityReporter(_activitySink, request.CallId);
        try
        {
            using (ToolConfirmationContext.EnterSubAgentScope(
                       allowAll: false,
                       origin: request.Origin,
                       cancellationToken: cancellationToken))
            {
                await foreach (var update in agent
                    .RunStreamingAsync(request.Prompt, cancellationToken)
                    .ConfigureAwait(false))
                {
                    if (update.Contents is null) continue;
                    foreach (var content in update.Contents)
                    {
                        switch (content)
                        {
                            case TextReasoningContent reasoning when !string.IsNullOrEmpty(reasoning.Text):
                                reporter.Thinking(reasoning.Text);
                                break;

                            case FunctionCallContent call:
                                reporter.ToolCall(
                                    call.Name,
                                    SubAgentFactory.SummarizeArguments(call.Arguments),
                                    call.CallId);
                                break;

                            case FunctionResultContent result:
                                reporter.ToolResult(
                                    result.Exception is not null
                                        ? $"❌ {result.Exception.Message}"
                                        : SubAgentFactory.SummarizeResult(result.Result),
                                    result.CallId);
                                break;

                            case TextContent text when !string.IsNullOrEmpty(text.Text):
                                output.Append(text.Text);
                                reporter.Text(text.Text);
                                break;
                        }
                    }
                }
            }
        }
        finally
        {
            // 正常结束、超时、预算超限或取消都要把最后一段缓冲吐出去，界面内容才与子智能体实际产出一致
            reporter.Flush();
        }

        return output.ToString().Trim();
    }

    /// <summary>
    /// 子智能体活动上报器（单次调用一个实例）。
    /// </summary>
    /// <remarks>
    /// 思考 / 正文按时间窗合并后再上报：内容全量保留，但不会逐 token 播成上千帧，
    /// 帧量与主智能体自身的流式输出同量级，避免把 SSE 订阅者挤成「慢订阅者」。
    /// 工具调用 / 结果先冲刷文本再即时上报，保证界面顺序与执行顺序一致。
    /// </remarks>
    /// <param name="sink">活动出口。</param>
    /// <param name="callId">派发该子智能体的 TaskSubAgent 调用标识。</param>
    private sealed class ActivityReporter(ISubAgentActivitySink sink, string callId)
    {
        /// <summary>文本增量的合并时间窗（毫秒）。</summary>
        private const int FlushMs = 150;

        private readonly StringBuilder _thinking = new();
        private readonly StringBuilder _text = new();
        private readonly Stopwatch _sinceFlush = Stopwatch.StartNew();

        /// <summary>当前缓冲的文本类型：思考与正文交替时必须先冲刷，不能混成一条。</summary>
        private NodeActivityKind _pendingKind = NodeActivityKind.Text;

        /// <summary>累积思考增量。</summary>
        /// <param name="delta">增量文本。</param>
        public void Thinking(string delta) => Append(NodeActivityKind.Thinking, _thinking, delta);

        /// <summary>累积正文增量。</summary>
        /// <param name="delta">增量文本。</param>
        public void Text(string delta) => Append(NodeActivityKind.Text, _text, delta);

        /// <summary>上报一次工具调用（先冲刷缓冲的文本）。</summary>
        /// <param name="toolName">工具名。</param>
        /// <param name="arguments">参数摘要。</param>
        /// <param name="innerCallId">子智能体内部工具调用标识。</param>
        public void ToolCall(string? toolName, string? arguments, string? innerCallId)
        {
            Flush();
            Publish(NodeActivityItem.ToolCall(toolName ?? "", arguments, innerCallId));
        }

        /// <summary>上报一次工具结果（先冲刷缓冲的文本）。</summary>
        /// <param name="content">结果摘要。</param>
        /// <param name="innerCallId">子智能体内部工具调用标识。</param>
        public void ToolResult(string? content, string? innerCallId)
        {
            Flush();
            Publish(NodeActivityItem.ToolResult(content, innerCallId));
        }

        /// <summary>把缓冲中的思考 / 正文吐出去；没有内容时什么也不做。</summary>
        public void Flush()
        {
            if (_thinking.Length > 0)
            {
                var thinking = _thinking.ToString();
                _thinking.Clear();
                Publish(NodeActivityItem.Thinking(thinking));
            }

            if (_text.Length > 0)
            {
                var text = _text.ToString();
                _text.Clear();
                Publish(NodeActivityItem.Text(text));
            }

            _sinceFlush.Restart();
        }

        private void Append(NodeActivityKind kind, StringBuilder buffer, string delta)
        {
            // 类型切换：先把上一类残留吐出去，保证界面上「思考 → 正文」的先后
            if (kind != _pendingKind)
            {
                Flush();
                _pendingKind = kind;
            }

            buffer.Append(delta);
            if (_sinceFlush.ElapsedMilliseconds >= FlushMs)
            {
                Flush();
            }
        }

        private void Publish(NodeActivityItem item)
        {
            try
            {
                sink.Publish(callId, item);
            }
            catch (Exception ex)
            {
                // 订阅方（UI）异常不能打断子智能体执行
                Logger.Warn($"子智能体活动上报失败: {ex.Message}");
            }
        }
    }
}