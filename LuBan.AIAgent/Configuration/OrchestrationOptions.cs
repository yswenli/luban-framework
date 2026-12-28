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
*Author：yswenli
*命名空间：LuBan.AIAgent.Configuration
*文件名： OrchestrationOptions
*版本号： V1.0.0.0
*唯一标识：新建
*当前的用户域：WALLE
*创建人：yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/7/31
*描述：编排子系统配置
*
*****************************************************************************/
namespace LuBan.AIAgent.Configuration;

/// <summary>
/// 编排子系统配置。
/// </summary>
public class OrchestrationOptions
{
    /// <summary>
    /// 获取或设置是否启用编排功能。
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// 获取或设置规划器使用的模型。null 表示继承主模型。
    /// </summary>
    public string? PlannerModel { get; set; }

    /// <summary>
    /// 获取或设置规划/反思调用时的推理强度。规划只需产出 JSON，推理模型（如 glm-5）默认开思考时会
    /// 长时间输出 reasoning 内容，导致单次规划耗时 1 分钟以上、表现为「长时间无响应」；
    /// 建议设为 <see cref="ReasoningEffort.None"/> 关闭思考。null（默认）表示不传递该参数，
    /// 沿用模型自身默认值（对不支持 reasoning_effort 的非推理模型保持兼容）。
    /// </summary>
    public ReasoningEffort? PlannerReasoningEffort { get; set; }

    /// <summary>
    /// 获取或设置 SubAgent 默认超时时间（秒）。默认 0 表示<b>无限期</b>等待子智能体完成；
    /// 显式配置大于 0 时作为节点执行的墙钟上限（需覆盖「多轮 LLM 调用 + 全部工具调用」的累计耗时）。
    /// 节点可通过 <see cref="Orchestration.Models.TaskNode.TimeoutSeconds"/> 单独覆盖（0/负数=无限）。
    /// </summary>
    public int DefaultNodeTimeoutSeconds { get; set; } = 0;

    /// <summary>
    /// 获取或设置调度并行度硬上限：任一时刻同时执行的节点数不得超过该值。
    /// 实际并行度 = <see cref="Orchestration.Models.TaskGraph.Parallelism"/> ?? 本值，
    /// 且不超过本值（LLM 给出的图级并行度会被 clamp 到此上限）。
    /// 0 = 不限（仅在显式配置时生效，此时图级并行度只受 MaxNodes 约束）。
    /// </summary>
    public int MaxParallelism { get; set; } = 5;

    /// <summary>
    /// 获取或设置单图谱最大节点数，防止 LLM 拆出过多节点。
    /// </summary>
    public int MaxNodes { get; set; } = 10;

    /// <summary>
    /// 获取或设置关键节点失败后的最大重规划尝试次数。0 表示禁用重规划。
    /// </summary>
    public int MaxReplanAttempts { get; set; } = 3;

    /// <summary>
    /// 获取或设置反思阶段 LLM 调用的超时时间（秒）。默认 0 表示<b>无限期</b>；
    /// 显式配置大于 0 时作为单次反思调用的上限。
    /// </summary>
    public int ReflectionTimeoutSeconds { get; set; } = 0;

    /// <summary>
    /// 获取或设置节点既未指定 Role、也未显式指定 ToolGroups 时使用的兜底工具组。
    /// 空列表表示不挂载任何工具（子 Agent 仅凭模型自身知识作答）。
    /// </summary>
    public List<string> DefaultToolGroups { get; set; } = new();
}
