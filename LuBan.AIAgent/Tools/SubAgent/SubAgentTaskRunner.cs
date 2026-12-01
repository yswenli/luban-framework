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
*描述：Task 工具的子代理执行器
*
*****************************************************************************/

using System.Text;

namespace LuBan.AIAgent.Tools.SubAgent;

/// <summary>
/// 一次子代理派发请求。
/// </summary>
public sealed class TaskSubAgentRequest
{
    /// <summary>交给子代理的任务描述（子代理看不到父会话历史，需自包含）。</summary>
    public required string Prompt { get; init; }

    /// <summary>子代理系统提示词（任务说明 + 工作区路径上下文）。</summary>
    public required string SystemPrompt { get; init; }

    /// <summary>子代理使用的模型名（provider:model）；null 表示沿用默认模型。</summary>
    public string? ModelName { get; init; }

    /// <summary>子代理可用的工具组。</summary>
    public IReadOnlyList<string> ToolGroups { get; init; } = [];
}

/// <summary>
/// 子代理执行器抽象：<see cref="TaskToolGroup"/> 只依赖该接口，
/// 便于单测注入假执行器（真实实现见 <see cref="SubAgentTaskRunner"/>）。
/// </summary>
public interface ISubAgentTaskRunner
{
    /// <summary>
    /// 执行一次子代理派发，返回子代理的最终文本结果。
    /// </summary>
    /// <param name="request">派发请求。</param>
    /// <param name="cancellationToken">取消令牌；取消时连同子代理在途工具调用一起中止。</param>
    /// <returns>子代理最终文本（已去除首尾空白）。</returns>
    System.Threading.Tasks.Task<string> RunAsync(
        TaskSubAgentRequest request, CancellationToken cancellationToken = default);
}

/// <summary>
/// 基于 <see cref="LuBanAgentFactory.CreateSubAgentAsync"/> 的子代理执行器。
/// </summary>
public sealed class SubAgentTaskRunner : ISubAgentTaskRunner
{
    private readonly LuBanAgentFactory _factory;

    /// <summary>创建执行器。</summary>
    /// <param name="factory">LuBan Agent 工厂。</param>
    public SubAgentTaskRunner(LuBanAgentFactory factory)
    {
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));
    }

    /// <inheritdoc />
    /// <remarks>
    /// 进入子代理确认作用域（<c>allowAll: false</c>）：子代理需要写文件时照常弹确认，
    /// 用户拒绝只让该次工具调用失败、不终止主代理回合；授权仍按会话共享。
    /// 不设置确认来源——现有来源文案固定为「编排节点」，对 Task 子代理会造成误导。
    /// </remarks>
    public async System.Threading.Tasks.Task<string> RunAsync(
        TaskSubAgentRequest request, CancellationToken cancellationToken = default)
    {
        var agent = await _factory.CreateSubAgentAsync(
            modelName: request.ModelName,
            toolGroups: request.ToolGroups,
            systemPrompt: request.SystemPrompt,
            cancellationToken: cancellationToken).ConfigureAwait(false);

        var output = new StringBuilder();
        using (ToolConfirmationContext.EnterSubAgentScope(allowAll: false))
        {
            await foreach (var update in agent
                .RunStreamingAsync(request.Prompt, cancellationToken)
                .ConfigureAwait(false))
            {
                foreach (var content in update.Contents)
                {
                    if (content is Microsoft.Extensions.AI.TextContent text
                        && !string.IsNullOrEmpty(text.Text))
                    {
                        output.Append(text.Text);
                    }
                }
            }
        }

        return output.ToString().Trim();
    }
}