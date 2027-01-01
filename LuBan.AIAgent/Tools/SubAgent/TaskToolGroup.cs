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
*描述：任务子智能体（TaskSubAgent）工具实现
*
*****************************************************************************/

using System.ComponentModel;
using System.Text;
using LuBan.AIAgent.Errors;

namespace LuBan.AIAgent.Tools.SubAgent;

/// <summary>
/// 任务子智能体（TaskSubAgent）工具实现。
/// <para>
/// 每次调用创建一个上下文隔离的子智能体（不继承父会话历史），执行完把最终文本返回主智能体。
/// 子智能体工具组取「当前全部已启用、非 opt-in 组」再剔除 <c>task</c> 与 <c>orchestration</c>，
/// 保证与主智能体能力一致且不会无限嵌套。
/// </para>
/// </summary>
public class TaskToolGroup
{
    /// <summary>工具组名。</summary>
    public const string GroupName = "task";

    /// <summary>对外暴露的工具名（任务子智能体 / task sub-agent）。</summary>
    public const string ToolName = "TaskSubAgent";

    /// <summary>子智能体不得继承的工具组：<c>task</c> 防递归，<c>orchestration</c> 防绕过主智能体调度，<c>todo</c> 防改写主会话待办清单。</summary>
    private static readonly string[] ExcludedGroups = [GroupName, "orchestration", "todo"];

    private readonly ISubAgentTaskRunner _runner;
    private readonly ToolPluginRegistry _registry;
    private readonly TaskToolOptions _options;
    private readonly string? _workspaceRoot;
    private readonly ISubAgentDispatchGate? _dispatchGate;

    /// <summary>创建任务子智能体工具组。</summary>
    /// <param name="runner">子智能体执行器。</param>
    /// <param name="registry">工具插件注册表（用于解析子智能体可用工具组）。</param>
    /// <param name="options">任务工具配置。</param>
    /// <param name="workspaceRoot">当前工作区根（注入子智能体路径上下文）；为空时取进程当前目录。</param>
    /// <param name="dispatchGate">
    /// 派发闸门；单回合收口软停窗口内拒绝新的派发（在途子智能体仍享受宽限期）。
    /// 为 null 时不设闸，保持旧行为。
    /// </param>
    public TaskToolGroup(
        ISubAgentTaskRunner runner,
        ToolPluginRegistry registry,
        TaskToolOptions options,
        string? workspaceRoot = null,
        ISubAgentDispatchGate? dispatchGate = null)
    {
        _runner = runner ?? throw new ArgumentNullException(nameof(runner));
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _options = options ?? new TaskToolOptions();
        _workspaceRoot = workspaceRoot;
        _dispatchGate = dispatchGate;
    }

    /// <summary>
    /// 把独立子任务派发给子智能体执行，并返回其最终结果。
    /// </summary>
    /// <param name="prompt">完整任务描述（背景、目标、约束、期望产出）。</param>
    /// <param name="description">任务短标题，仅用于提示词与时间线展示。</param>
    /// <param name="agentType">子智能体类型/角色说明，仅用于提示词；可为空。</param>
    /// <param name="modelName">子智能体模型（provider:model）；省略沿用默认模型。</param>
    /// <param name="maxIterations">可选的模型调用轮次预算；省略用宿主默认值，传值会被钳制到 [5, 上限]。</param>
    /// <param name="cancellationToken">取消令牌；取消会中止子智能体及其在途工具调用。</param>
    /// <returns>子智能体最终文本结果。</returns>
    [Description("任务子智能体（task sub-agent）：把一个独立子任务派发给上下文隔离的子智能体执行，并返回其最终结果。子智能体看不到当前会话历史：prompt 必须自包含（背景、目标、约束、期望产出）。适合拆分并行研究与实现任务；同一任务里连续的小步不要逐条派发。子智能体有独立的模型调用轮次与超时预算，任务描述要明确范围与产出，避免开放式探索。")]
    public async System.Threading.Tasks.Task<ToolResult<string>> DispatchAsync(
        [Description("交给子智能体的完整任务描述：背景、目标、约束、期望产出，必须自包含，不能假设子智能体看过当前对话")] string prompt,
        [Description("任务短标题（3-12 字，用于时间线与日志展示）")] string? description = null,
        [Description("可选的子智能体类型/角色（如 general-purpose、implementer、reviewer），仅影响提示词与展示")] string? agentType = null,
        [Description("可选的子智能体模型名（provider:model）；省略则沿用当前默认模型")] string? modelName = null,
        [Description("可选：本任务允许的模型调用轮次预算（同一次响应内并行多个工具算一轮），不传用宿主默认值；服务端钳制到 5~宿主上限（默认与主智能体轮次上限一致）。仅对任务复杂度有把握时填写")] int? maxIterations = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(prompt))
        {
            return ToolResult.Fail<string>(
                "prompt 不能为空：请写清子任务的目标、背景、约束与期望产出，子智能体看不到当前对话历史。");
        }

        // 单回合收口软停窗口内拒绝新派发：在途子智能体仍享受宽限期继续收尾，
        // 新派发只会白耗预算且大概率在宽限到期时被强杀，拿不到任何结果。
        if (_dispatchGate?.ShouldRefuseDispatch == true)
        {
            return ToolResult.Fail<string>(
                "本轮已触发单回合上限收口，正在等待在途子智能体收尾：不再派发新的子智能体任务。"
                + "请直接基于已有信息继续或给出结论；确需派发请等下一轮。");
        }

        var groups = ResolveToolGroups();
        var effectiveMaxIterations = ResolveMaxIterations(maxIterations);
        var request = new TaskSubAgentRequest
        {
            Prompt = prompt,
            SystemPrompt = BuildSystemPrompt(agentType, description, effectiveMaxIterations, _options.TimeoutSeconds),
            ModelName = string.IsNullOrWhiteSpace(modelName) ? null : modelName.Trim(),
            ToolGroups = groups,
            // 子智能体活动按「派发它的那次 TaskSubAgent 调用」归组：宿主界面据此把活动挂到对应行上
            CallId = ToolInvocationRegistry.CurrentCallId ?? "",
            MaxIterations = effectiveMaxIterations,
            Origin = BuildOrigin(agentType, description, prompt)
        };

        string result;
        using var timeoutCts = _options.TimeoutSeconds > 0
            ? CancellationTokenSource.CreateLinkedTokenSource(cancellationToken)
            : null;
        if (timeoutCts is not null)
        {
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(_options.TimeoutSeconds));
        }

        try
        {
            var runTask = _runner.RunAsync(request, timeoutCts?.Token ?? cancellationToken);
            if (timeoutCts is not null)
            {
                try
                {
                    // 外部计时兜底：即使子智能体卡在不响应 token 的工具/确认等待里，
                    // TaskSubAgent 调用也能在预算时间内返回；WaitAsync 自带计时器会随任务完成释放，不残留长定时器。
                    result = await runTask.WaitAsync(
                        TimeSpan.FromSeconds(_options.TimeoutSeconds), cancellationToken).ConfigureAwait(false);
                }
                catch (TimeoutException)
                {
                    if (runTask.IsCompletedSuccessfully)
                    {
                        result = await runTask.ConfigureAwait(false);
                    }
                    else
                    {
                        timeoutCts.Cancel();
                        Observe(runTask);
                        cancellationToken.ThrowIfCancellationRequested();
                        return ToolResult.Fail<string>(
                            $"子智能体执行超时（{_options.TimeoutSeconds} 秒）已中止。请缩小任务范围、拆分任务或在主会话中继续。");
                    }
                }
            }
            else
            {
                result = await runTask.ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && timeoutCts?.IsCancellationRequested == true)
        {
            return ToolResult.Fail<string>(
                $"子智能体执行超时（{_options.TimeoutSeconds} 秒）已中止。请缩小任务范围、拆分任务或在主会话中继续。");
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested && timeoutCts?.IsCancellationRequested == true)
        {
            return ToolResult.Fail<string>(
                $"子智能体执行超时（{_options.TimeoutSeconds} 秒）已中止。请缩小任务范围、拆分任务或在主会话中继续。");
        }
        catch (SubAgentBudgetExceededException ex)
        {
            return ToolResult.Fail<string>(ex.Message);
        }
        catch (AgentApiException ex)
        {
            return ToolResult.Fail<string>($"子智能体执行失败：{ex.Error.FriendlyMessage}");
        }

        if (string.IsNullOrWhiteSpace(result))
        {
            return ToolResult.Fail<string>(
                "子智能体已结束，但没有返回任何文本结果。请调整任务描述（明确要求输出结论）后重试。");
        }

        var limit = Math.Max(1000, _options.MaxResultCharacters);
        var data = result.Length <= limit
            ? result
            : result[..limit] + $"\n\n…（结果已截断：原始长度 {result.Length} 字，上限 {limit} 字）";
        return ToolResult.Ok(data, $"子智能体已完成任务（{result.Length} 字）");
    }

    /// <summary>
    /// 解析子智能体可用工具组：全部已启用、非 opt-in 组，剔除 <c>task</c>、<c>orchestration</c> 与 <c>todo</c>。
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

    /// <summary>观察超时后被放弃的后台任务异常，避免未观察异常。</summary>
    private static void Observe(System.Threading.Tasks.Task task)
        => _ = task.ContinueWith(
            static t => _ = t.Exception,
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);

    /// <summary>解析生效的模型调用轮次预算：未传或非正数回退配置默认值；传了则钳制到 [5, 上限]。</summary>
    private int? ResolveMaxIterations(int? requested)
    {
        var configured = _options.MaxIterations > 0 ? _options.MaxIterations : (int?)null;
        if (requested is not > 0)
            return configured;

        const int floor = 5;
        var ceiling = _options.MaxIterationsCeiling > 0
            ? _options.MaxIterationsCeiling
            : TaskToolOptions.DefaultMaxIterationsCeiling;
        return Math.Clamp(requested.Value, floor, Math.Max(floor, ceiling));
    }

    /// <summary>构建任务子智能体（TaskSubAgent）的确认来源（仅用于宿主确认 UI 标注，不参与授权判定）。</summary>
    private static ToolConfirmationOrigin? BuildOrigin(string? agentType, string? description, string prompt)
    {
        var role = string.IsNullOrWhiteSpace(agentType) ? null : agentType.Trim();
        var desc = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        if (desc is null)
        {
            // 没有任务短标题时用任务描述开头兜底，避免确认框只显示「来自子智能体」却不知道是哪个
            var compact = prompt.Replace('\r', ' ').Replace('\n', ' ').Trim();
            desc = compact.Length <= 40 ? compact : compact[..40] + "…";
        }
        return new ToolConfirmationOrigin(Role: role, Description: desc, Kind: ToolConfirmationOrigin.SubAgentKind);
    }

    /// <summary>
    /// 构建子智能体系统提示词：角色说明 + 工作区路径上下文。
    /// 子智能体不继承父 Agent 系统提示词，缺少路径上下文时会漏传 rootPath/path 参数。
    /// </summary>
    private string BuildSystemPrompt(string? agentType, string? description, int? maxIterations, int timeoutSeconds)
    {
        var root = string.IsNullOrWhiteSpace(_workspaceRoot)
            ? Environment.CurrentDirectory
            : _workspaceRoot!;

        var builder = new StringBuilder();
        builder.AppendLine("你是主智能体委派的一次性子智能体，只能看到本条任务描述，看不到主智能体与用户的对话历史。");
        builder.AppendLine("请专注把这次委派的任务做完：自行判断、自行使用工具推进，不要讨论与任务无关的内容。");
        builder.AppendLine("这是有轮次与时间预算的窄任务：只做任务描述明确要求的事，不要把任务扩展成对代码库的全面核查或重写；达到预算前若已足以作答，立即输出结论和未决问题。");
        if (maxIterations is > 0 || timeoutSeconds > 0)
        {
            var budget = new List<string>();
            if (maxIterations is > 0) budget.Add($"最多 {maxIterations} 轮模型调用（同一次响应内并行多个工具算一轮）");
            if (timeoutSeconds > 0) budget.Add($"总时长不超过 {timeoutSeconds} 秒");
            builder.AppendLine($"本次任务预算：{string.Join("、", budget)}；超出预算会被中止，请优先直接给出结论。");
        }
        builder.AppendLine("任务描述限定只读某个文档或范围时，不要额外读代码、运行脚本或加载无关工具。");
        builder.AppendLine("只有确实需要用户拍板时才调用 AskUserQuestion；其余情况直接执行。");
        builder.AppendLine("完成后用简洁中文给出结果：做了什么、关键证据（文件路径 / 命令输出摘要）、遗留问题或风险。");
        builder.AppendLine("除非任务明确要求，不要提交代码，也不要执行不可撤销的破坏性操作。");
        if (!string.IsNullOrWhiteSpace(agentType))
        {
            builder.AppendLine($"子智能体类型：{agentType.Trim()}。");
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
        builder.AppendLine("- 搜索内容用 Grep，必须缩小范围：显式给 rootPath（具体模块/目录，不要只给工作区根或 \".\"）或 filePattern（如 *.cs、src/**/*.ts）；两者都没有的全库检索会被拒绝，列文件用 LS/Glob");
        builder.AppendLine("- 示例: Grep(rootPath=\"src\", filePattern=\"*.cs\", pattern=\"关键字\") 或 Grep(filePattern=\"*.cs\", pattern=\"关键字\")");
        builder.AppendLine("- 示例: LS(path=\".\")");
        return builder.ToString();
    }
}