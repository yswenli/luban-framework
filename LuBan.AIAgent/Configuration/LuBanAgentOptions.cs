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
*命名空间：LuBan.AIAgent.Configuration
*文件名： LuBanAgentOptions
*版本号： V1.0.0.0
*唯一标识：fde975de-ebb3-461b-b27c-bd1c7851c625
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/7/31
*描述：LuBan Agent 配置选项
*
*=================================================
*修改标记
*修改时间：2026/7/31
*修改人： yswenli
*版本号： V1.0.0.0
*描述：LuBan Agent 配置选项
*
*****************************************************************************/
namespace LuBan.AIAgent.Configuration;

/// <summary>
/// LuBan Agent 配置选项
/// </summary>
public class LuBanAgentOptions
{
    /// <summary>
    /// 默认模型名称，格式 "provider:model"
    /// </summary>
    public string? DefaultModel { get; set; }

    /// <summary>
    /// 系统提示词
    /// </summary>
    public string? SystemPrompt { get; set; }

    /// <summary>
    /// Agent 描述
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// 最大工具循环迭代次数
    /// </summary>
    public int MaxToolLoopIterations { get; set; } = 10;

    /// <summary>
    /// 是否允许同一轮内的多个工具调用并发执行。默认 false（逐个串行）。
    /// <para>
    /// 开启后，模型在一条消息里发出的多个 <c>TaskSubAgent</c> 任务子智能体会真正同时推进；
    /// 文件系统、脚本（Bash/Lua/Python）与 Git 工具仍会按工作区串行排队
    /// （见 ToolConcurrencyPolicy / ToolConcurrencyGate），避免同一文件/同一仓库的并发写
    /// 互相覆盖或抢占 .git/index.lock。其余工具不受此开关影响。
    /// </para>
    /// </summary>
    public bool ConcurrentToolInvocation { get; set; }

    /// <summary>
    /// 模型端点列表。每项是一个可用的 provider:model 组合；
    /// 同一 Provider 可配置多个模型，但 ApiKey / BaseUrl 必须一致。
    /// </summary>
    public List<ModelEndpointOptions> Models { get; set; } = new();

    /// <summary>
    /// 工具组配置
    /// </summary>
    public ToolGroupOptions Tools { get; set; } = new();

    /// <summary>
    /// 工具延迟加载：核心工具常驻，其余工具按需加载。
    /// </summary>
    public DeferredToolOptions DeferredTools { get; set; } = new();

    /// <summary>
    /// MCP 运行期配置。
    /// </summary>
    public McpOptions Mcp { get; set; } = new();

    /// <summary>
    /// 外部插件程序集列表
    /// </summary>
    public List<string> ExternalPlugins { get; set; } = new();

    /// <summary>
    /// Session 历史与压缩配置
    /// </summary>
    public SessionOptions Session { get; set; } = new();

    /// <summary>
    /// 获取或设置编排子系统配置。
    /// </summary>
    public OrchestrationOptions? Orchestration { get; set; }

    /// <summary>
    /// Base 行为规则内容覆盖（缺省用内置中文默认文本）
    /// </summary>
    public string? BaseBehavior { get; set; }

    /// <summary>
    /// 当前工作区根目录（由宿主在初始化 Agent 时显式设置）。
    /// 用于向子智能体注入路径上下文，避免子智能体因不知道工作区根目录而漏传
    /// <c>rootPath</c>/<c>path</c> 等必填参数。null 表示未设置。
    /// </summary>
    public string? WorkspaceRoot { get; set; }

    /// <summary>
    /// 是否按登录用户隔离工作区（&lt;WorkspaceRoot&gt;/users/&lt;userId&gt;）。默认 false，CLI/Codex 语义不变。
    /// </summary>
    public bool IsolateWorkspaceByUser { get; set; }

    /// <summary>附件来源解析与落盘配置。</summary>
    public AttachmentsOptions Attachments { get; set; } = new();

    /// <summary>
    /// 工具调用确认策略配置（工具名分类集合，可在配置文件中覆盖以适配自定义工具）
    /// </summary>
    public ToolConfirmationOptions Confirmation { get; set; } = new();

    /// <summary>
    /// 用户交互提问配置（等待作答上限）
    /// </summary>
    public InteractionOptions Interaction { get; set; } = new();

    /// <summary>
    /// API 重试配置（限流/5xx/网络错误/超时的自动退避重试）
    /// </summary>
    public ApiRetryOptions ApiRetry { get; set; } = new();

    /// <summary>
    /// 重试通知回调（不可配置绑定，由宿主在启动时设置；回调在调用线程执行，宿主需自行编组到 UI 线程）。
    /// 标记 JsonIgnore 以避免宿主在序列化配置对象时误触发回调。
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public Action<AgentRetryNotice>? OnApiRetry { get; set; }

    /// <summary>
    /// 内置技能的定义来源。默认 <see cref="CapabilitySource.Code"/>（运行期注册表使用代码内置定义）；
    /// 数据库型宿主设为 <see cref="CapabilitySource.Config"/>，代码内置只作为
    /// <c>BuiltinSkillCatalog</c> 的定义源供宿主 seed 入表，不进入运行时技能注册表。
    /// 内置规则带判定逻辑、无法用数据行等价表达，始终由代码内置提供（停用状态可落表）。
    /// </summary>
    public CapabilitySource CapabilitySource { get; set; } = CapabilitySource.Code;

    /// <summary>
    /// 循环防护配置（连续重复调用同一工具时注入提醒；总轮次硬上限仍由 <see cref="MaxToolLoopIterations"/> 控制）
    /// </summary>
    public LoopGuardOptions LoopGuard { get; set; } = new();
}

/// <summary>
/// 内置能力定义来源。
/// </summary>
public enum CapabilitySource
{
    /// <summary>代码内置定义直接进入运行时注册表（框架默认）。</summary>
    Code = 0,

    /// <summary>代码内置技能只作 seed 源，运行时技能全部来自 config 读取器（数据库宿主）。</summary>
    Config = 1
}

/// <summary>
/// 循环防护配置：只在模型以相同参数连续重复调用同一工具时注入系统提醒，
/// 不再按「连续纯工具调用轮数」要求模型停止，避免正常的长流程多轮工具调用被中途截断。
/// </summary>
public class LoopGuardOptions
{
    /// <summary>
    /// 是否启用重复工具调用防护，默认 true
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// 同一工具以相同参数连续重复调用的阈值（默认 3）
    /// </summary>
    public int MaxRepeatedCalls { get; set; } = 3;
}

/// <summary>
/// 工具调用确认策略配置。
/// 三个数组均以工具方法名（如 RunShellAsync）为元素，用于对工具做分类筛选。
/// 语义：<b>留空 = 使用服务内置默认集合；配置了任意项 = 整体替换默认集合</b>
/// （配置绑定器对已有初始值的属性是追加而非替换，故此处默认留空，默认值由
/// <see cref="Abstractions.ToolConfirmationService"/> 持有并回退）。
/// 若需要"故意清空某类"，可在运行期改写
/// <see cref="Abstractions.IToolConfirmationService"/> 上的同名读写属性。
/// </summary>
public class ToolConfirmationOptions
{
    /// <summary>
    /// 免确认名单：命中则在需要人工确认的环节直接放行，不再打断用户。
    /// 典型用途是把受信任的 MCP 工具（名称形如 <c>mcp_{client}_{tool}</c>）或
    /// 低风险的浏览器类操作排除在确认之外。
    /// 与内置默认项（当前为本地记忆 <c>MemorySave</c> / <c>MemorySearch</c> / <c>MemoryList</c>、
    /// 编排工具 <c>plan_task</c> / <c>run_orchestration</c>、用户提问 <c>AskUserQuestion</c>）取并集：
    /// 宿主可追加，但无法整体抹掉内置项。
    /// 注意：本名单只免除"询问用户"，不改变 Plan 模式语义——
    /// Plan 下有副作用的工具仍只记录计划项、不执行。
    /// </summary>
    public string[] AutoConfirmTools { get; set; } = [];

    /// <summary>
    /// 删除类工具集合：无论路径是否在工作区内、无论何种放行策略，都必须确认。
    /// 留空时使用内置默认集合。
    /// </summary>
    public string[] AlwaysConfirmTools { get; set; } = [];

    /// <summary>
    /// 只读工具集合：Plan 模式下这些工具无副作用，直接放行，
    /// 保证 Agent 能读取上下文产出计划；其余工具记录为计划项且不执行。
    /// 留空时使用内置默认集合。
    /// </summary>
    public string[] ReadOnlyTools { get; set; } = [];

    /// <summary>Web 端工具确认等待上限（秒），超时按拒绝处理。默认 60。</summary>
    public int TimeoutSeconds { get; set; } = 60;

    /// <summary>是否向宿主暴露确认 broker；关闭时确认回调直接拒绝。默认 true。</summary>
    public bool BrokerEnabled { get; set; } = true;
}

/// <summary>
/// 用户交互提问配置。
/// </summary>
public class InteractionOptions
{
    /// <summary>
    /// 等待用户作答的上限（秒）。默认 0，表示沿用 <see cref="ToolConfirmationOptions.TimeoutSeconds"/>。
    /// 提问需逐题点选或输入，通常比工具确认更耗时，宿主可单独放宽。
    /// </summary>
    public int TimeoutSeconds { get; set; }
}

/// <summary>
/// Session 历史与压缩配置
/// </summary>
public class SessionOptions
{
    /// <summary>
    /// 压缩后保留的消息数（默认 20）
    /// </summary>
    public int CompactTargetMessages { get; set; } = 20;

    /// <summary>
    /// 超出保留数多少条后触发压缩（默认 10，即超过 30 条触发）
    /// </summary>
    public int CompactThreshold { get; set; } = 10;
}

/// <summary>
/// API 重试配置。
/// </summary>
public class ApiRetryOptions
{
    /// <summary>
    /// 是否启用自动重试（关闭时等效于最大尝试次数 1）
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// 最大尝试次数（含首次调用），默认 3
    /// </summary>
    public int MaxAttempts { get; set; } = 3;

    /// <summary>
    /// 首次重试的基础延迟（毫秒），默认 1000
    /// </summary>
    public int BaseDelayMs { get; set; } = 1000;

    /// <summary>
    /// 指数退避倍数，默认 2（1s、2s…）
    /// </summary>
    public double BackoffFactor { get; set; } = 2;

    /// <summary>
    /// 单次重试等待上限（毫秒），默认 30000；对 Retry-After 与退避计算结果统一收口，
    /// 避免服务端返回超大 Retry-After 或畸形配置导致等待溢出/异常
    /// </summary>
    public int MaxDelayMs { get; set; } = 30000;
}