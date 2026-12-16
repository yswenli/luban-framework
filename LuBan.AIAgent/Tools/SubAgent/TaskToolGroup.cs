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
*文件名： TaskToolGroup
*版本号： V1.0.0.0
*唯一标识：7d2f9c48-1a63-4be0-9f27-5c8e1b4d3a09
*当前的用户域：WALLE
*创建人：yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/12/1
*描述：子代理派发工具实现（Task）
*
*****************************************************************************/

using System.ComponentModel;
using System.Text;

namespace LuBan.AIAgent.Tools.SubAgent;

/// <summary>
/// 子代理派发工具实现。
/// <para>
/// 每次调用创建一个上下文隔离的子代理（不继承父会话历史），执行完把最终文本返回主代理。
/// 子代理工具组取「当前全部已启用、非 opt-in 组」再剔除 <c>task</c> 与 <c>orchestration</c>，
/// 保证与主代理能力一致且不会无限嵌套。
/// </para>
/// </summary>
public class TaskToolGroup
{
    /// <summary>工具组名。</summary>
    public const string GroupName = "task";

    /// <summary>对外暴露的工具名。</summary>
    public const string ToolName = "Task";

    /// <summary>子代理不得继承的工具组：<c>task</c> 防递归，<c>orchestration</c> 防绕过主代理调度，<c>todo</c> 防改写主会话待办清单。</summary>
    private static readonly string[] ExcludedGroups = [GroupName, "orchestration", "todo"];

    private readonly ISubAgentTaskRunner _runner;
    private readonly ToolPluginRegistry _registry;
    private readonly TaskToolOptions _options;
    private readonly string? _workspaceRoot;

    /// <summary>创建 Task 工具组。</summary>
    /// <param name="runner">子代理执行器。</param>
    /// <param name="registry">工具插件注册表（用于解析子代理可用工具组）。</param>
    /// <param name="options">任务工具配置。</param>
    /// <param name="workspaceRoot">当前工作区根（注入子代理路径上下文）；为空时取进程当前目录。</param>
    public TaskToolGroup(
        ISubAgentTaskRunner runner,
        ToolPluginRegistry registry,
        TaskToolOptions options,
        string? workspaceRoot = null)
    {
        _runner = runner ?? throw new ArgumentNullException(nameof(runner));
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _options = options ?? new TaskToolOptions();
        _workspaceRoot = workspaceRoot;
    }

    /// <summary>
    /// 把独立子任务派发给子代理执行，并返回其最终结果。
    /// </summary>
    /// <param name="prompt">完整任务描述（背景、目标、约束、期望产出）。</param>
    /// <param name="description">任务短标题，仅用于提示词与时间线展示。</param>
    /// <param name="agentType">子代理类型/角色说明，仅用于提示词；可为空。</param>
    /// <param name="modelName">子代理模型（provider:model）；省略沿用默认模型。</param>
    /// <param name="cancellationToken">取消令牌；取消会中止子代理及其在途工具调用。</param>
    /// <returns>子代理最终文本结果。</returns>
    [Description("把一个独立子任务派发给上下文隔离的子代理执行，并返回其最终结果。子代理看不到当前会话历史：prompt 必须自包含（背景、目标、约束、期望产出）。适合拆分并行研究与实现任务；同一任务里连续的小步不要逐条派发。")]
    public async System.Threading.Tasks.Task<ToolResult<string>> DispatchAsync(
        [Description("交给子代理的完整任务描述：背景、目标、约束、期望产出，必须自包含，不能假设子代理看过当前对话")] string prompt,
        [Description("任务短标题（3-12 字，用于时间线与日志展示）")] string? description = null,
        [Description("可选的子代理类型/角色（如 general-purpose、implementer、reviewer），仅影响提示词与展示")] string? agentType = null,
        [Description("可选的子代理模型名（provider:model）；省略则沿用当前默认模型")] string? modelName = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(prompt))
        {
            return ToolResult.Fail<string>(
                "prompt 不能为空：请写清子任务的目标、背景、约束与期望产出，子代理看不到当前对话历史。");
        }

        var groups = ResolveToolGroups();
        var request = new TaskSubAgentRequest
        {
            Prompt = prompt,
            SystemPrompt = BuildSystemPrompt(agentType, description),
            ModelName = string.IsNullOrWhiteSpace(modelName) ? null : modelName.Trim(),
            ToolGroups = groups,
            // 子代理活动按「派发它的那次 Task 调用」归组：宿主界面据此把活动挂到对应行上
            CallId = ToolInvocationRegistry.CurrentCallId ?? ""
        };

        var result = await _runner.RunAsync(request, cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(result))
        {
            return ToolResult.Fail<string>(
                "子代理已结束，但没有返回任何文本结果。请调整任务描述（明确要求输出结论）后重试。");
        }

        var limit = Math.Max(1000, _options.MaxResultCharacters);
        var data = result.Length <= limit
            ? result
            : result[..limit] + $"\n\n…（结果已截断：原始长度 {result.Length} 字，上限 {limit} 字）";
        return ToolResult.Ok(data, $"子代理已完成任务（{result.Length} 字）");
    }

    /// <summary>
    /// 解析子代理可用工具组：全部已启用、非 opt-in 组，剔除 <c>task</c>、<c>orchestration</c> 与 <c>todo</c>。
    /// </summary>
    /// <returns>工具组名列表（去重、忽略大小写）。</returns>
    public IReadOnlyList<string> ResolveToolGroups()
    {
        var excluded = new HashSet<string>(ExcludedGroups, StringComparer.OrdinalIgnoreCase);
        return _registry.GetEnabledPlugins()
            .Where(plugin => !plugin.IsOptIn)
            .Select(plugin => plugin.GroupName)
            .Where(group => !excluded.Contains(group))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// 构建子代理系统提示词：角色说明 + 工作区路径上下文。
    /// 子代理不继承父 Agent 系统提示词，缺少路径上下文时会漏传 rootPath/path 参数。
    /// </summary>
    private string BuildSystemPrompt(string? agentType, string? description)
    {
        var root = string.IsNullOrWhiteSpace(_workspaceRoot)
            ? Environment.CurrentDirectory
            : _workspaceRoot!;

        var builder = new StringBuilder();
        builder.AppendLine("你是主代理委派的一次性子代理，只能看到本条任务描述，看不到主代理与用户的对话历史。");
        builder.AppendLine("请专注把这次委派的任务做完：自行判断、自行使用工具推进，不要讨论与任务无关的内容。");
        builder.AppendLine("只有确实需要用户拍板时才调用 AskUserQuestion；其余情况直接执行。");
        builder.AppendLine("完成后用简洁中文给出结果：做了什么、关键证据（文件路径 / 命令输出摘要）、遗留问题或风险。");
        builder.AppendLine("除非任务明确要求，不要提交代码，也不要执行不可撤销的破坏性操作。");
        if (!string.IsNullOrWhiteSpace(agentType))
        {
            builder.AppendLine($"子代理类型：{agentType.Trim()}。");
        }
        if (!string.IsNullOrWhiteSpace(description))
        {
            builder.AppendLine($"任务标题：{description.Trim()}。");
        }
        builder.AppendLine();
        builder.AppendLine($"当前工作区根目录: {root}");
        builder.AppendLine("路径使用说明：");
        builder.AppendLine($"- 调用文件系统工具时，rootPath 参数请使用工作区根目录的绝对路径 \"{root}\"，或使用 \".\"（已指向工作区根目录）");
        builder.AppendLine("- 任何情况下都不要省略 rootPath/path 参数；不确定时传 \".\"");
        builder.AppendLine("- 示例: Grep(rootPath=\".\", pattern=\"关键字\")");
        builder.AppendLine("- 示例: LS(path=\".\")");
        return builder.ToString();
    }
}