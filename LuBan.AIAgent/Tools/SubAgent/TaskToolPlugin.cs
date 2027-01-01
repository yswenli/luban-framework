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
*文件名： TaskToolPlugin
*版本号： V1.0.0.0
*唯一标识：4a6e2d19-3c7b-4f85-a0d3-9b8e5c1f2d47
*当前的用户域：WALLE
*创建人：yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/12/1
*描述：任务子智能体（TaskSubAgent）工具组插件
*
*****************************************************************************/

using Microsoft.Extensions.Options;

namespace LuBan.AIAgent.Tools.SubAgent;

/// <summary>
/// 任务子智能体（TaskSubAgent）工具组插件（非 opt-in，默认启用）。
/// </summary>
public class TaskToolPlugin : ILuBanToolPlugin
{
    private readonly LuBanAgentOptions _agentOptions;
    private readonly TaskToolOptions _options;

    /// <summary>创建插件。</summary>
    /// <param name="options">Agent 配置（读取 <c>Tools:Task</c>）。</param>
    public TaskToolPlugin(IOptions<LuBanAgentOptions> options)
    {
        _agentOptions = options.Value;
        _options = _agentOptions.Tools.Task;
    }

    /// <inheritdoc />
    public string GroupName => TaskToolGroup.GroupName;

    /// <inheritdoc />
    public string? Description => "任务子智能体（task sub-agent）：把独立子任务交给上下文隔离的子智能体执行";

    /// <inheritdoc />
    public bool IsEnabled(LuBanAgentOptions options) => options.Tools.Task.Enabled;

    /// <inheritdoc />
    public IReadOnlyList<AIFunction> GetTools(DiContainer sp, ToolGroupOptions? toolsOptions = null)
    {
        // 具体类型才能拿到 CreateSubAgentAsync；AddLuBanAgentDefaults 已注册该类型。
        var factory = sp.GetService<LuBanAgentFactory>();
        if (factory is null)
        {
            return Array.Empty<AIFunction>();
        }

        var registry = sp.GetRequiredService<ToolPluginRegistry>();
        var session = sp.GetService<ISessionContext>();
        var workspaceRoot = string.IsNullOrWhiteSpace(session?.EffectiveRoot)
            ? _agentOptions.WorkspaceRoot
            : session!.EffectiveRoot;

        var group = new TaskToolGroup(
            new SubAgentTaskRunner(factory, sp.GetService<ISubAgentActivitySink>() ?? new NullSubAgentActivitySink()),
            registry,
            _options,
            workspaceRoot,
            sp.GetService<ISubAgentDispatchGate>());
        return
        [
            AIFunctionFactoryHelper.Create(
                group, nameof(TaskToolGroup.DispatchAsync), name: TaskToolGroup.ToolName),
        ];
    }
}