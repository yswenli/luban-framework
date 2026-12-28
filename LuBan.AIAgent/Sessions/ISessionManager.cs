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
*命名空间：LuBan.AIAgent.Sessions
*文件名： ISessionManager
*版本号： V1.0.0.0
*唯一标识：16dd929d-87db-4a59-ab7e-1ee9d434caad
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/7/27
*描述：Session 管理接口（在库中定义，不包含具体实现）
*
*=================================================
*修改标记
*修改时间：2026/7/27
*修改人： yswenli
*版本号： V1.0.0.0
*描述：Session 管理接口（在库中定义，不包含具体实现）
*
*****************************************************************************/

namespace LuBan.AIAgent.Sessions;

/// <summary>
/// Session 管理接口 - 在 LuBan.AIAgent 中定义，在 ConsoleApp 中实现
/// </summary>
public interface ISessionManager
{
    /// <summary>
    /// 创建新会话（归属当前用户）
    /// </summary>
    /// <param name="title">会话标题</param>
    /// <param name="workspaceId">绑定的工作区ID（可选；由调用方显式传入，避免依赖全局「当前工作区」）</param>
    /// <returns>会话信息</returns>
    Task<SessionInfo> CreateSessionAsync(string? title = null, string? workspaceId = null);

    /// <summary>
    /// 获取会话
    /// </summary>
    /// <param name="sessionId">会话ID</param>
    /// <returns>会话信息</returns>
    Task<SessionInfo?> GetSessionAsync(string sessionId);

    /// <summary>
    /// 获取当前用户的所有会话
    /// </summary>
    /// <returns>会话列表</returns>
    Task<IEnumerable<SessionInfo>> GetUserSessionsAsync();

    /// <summary>
    /// 更新会话标题
    /// </summary>
    /// <param name="sessionId">会话ID</param>
    /// <param name="title">新标题</param>
    Task UpdateSessionTitleAsync(string sessionId, string title);

    /// <summary>
    /// 删除会话
    /// </summary>
    /// <param name="sessionId">会话ID</param>
    Task DeleteSessionAsync(string sessionId);

    /// <summary>
    /// 添加消息到会话
    /// </summary>
    /// <param name="sessionId">会话ID</param>
    /// <param name="role">消息角色</param>
    /// <param name="content">消息内容</param>
    /// <param name="tokens">Token 数量（可选）</param>
    /// <param name="thinking">AI 思考内容（reasoning，仅 assistant 角色有，可选）</param>
    /// <param name="attachments">附件元数据 JSON（序列化的 AttachmentInfo 数组，可选）</param>
    /// <param name="toolCalls">工具调用信息 JSON（名称/调用ID/参数，仅 assistant 消息可能有，可选）</param>
    /// <param name="segments">有序段落 JSON（<see cref="SessionMessageSegment"/> 数组，仅 assistant 消息可能有，可选）</param>
    /// <param name="durationMs">本轮回复耗时（毫秒，仅 assistant 消息可能有，可选）</param>
    /// <returns>消息信息</returns>
    Task<SessionMessage> AddMessageAsync(string sessionId, string role, string content, int? tokens = null, string? thinking = null, string? attachments = null, string? toolCalls = null, string? segments = null, int? durationMs = null);

    /// <summary>
    /// 获取会话消息
    /// </summary>
    /// <param name="sessionId">会话ID</param>
    /// <param name="limit">限制数量（可选）</param>
    /// <returns>消息列表</returns>
    Task<IEnumerable<SessionMessage>> GetMessagesAsync(string sessionId, int? limit = null);

    /// <summary>
    /// 获取会话最近 N 条消息。
    /// </summary>
    /// <param name="sessionId">会话ID</param>
    /// <param name="count">消息数量。</param>
    /// <returns>消息列表（时间正序）。</returns>
    Task<IEnumerable<SessionMessage>> GetLatestMessagesAsync(string sessionId, int count);

    /// <summary>
    /// 清除会话消息
    /// </summary>
    /// <param name="sessionId">会话ID</param>
    Task ClearMessagesAsync(string sessionId);

    /// <summary>
    /// 获取会话统计信息
    /// </summary>
    /// <param name="sessionId">会话ID</param>
    /// <returns>统计信息</returns>
    Task<SessionStats> GetSessionStatsAsync(string sessionId);

    /// <summary>
    /// 设置当前活动会话
    /// </summary>
    /// <param name="sessionId">会话ID</param>
    Task SetCurrentSessionAsync(string sessionId);

    /// <summary>
    /// 清除当前会话（切换到无会话状态）
    /// </summary>
    void ClearCurrentSession();

    /// <summary>
    /// 当前活动会话
    /// </summary>
    SessionInfo? CurrentSession { get; }

    /// <summary>
    /// 物理删除全部会话及消息数据
    /// </summary>
    /// <param name="workspaceId">清除后需重建「新会话」时绑定的工作区ID（可选；null 时不重建）</param>
    Task ClearAllSessionsAsync(string? workspaceId = null);

    /// <summary>
    /// 获取全局会话统计
    /// </summary>
    /// <param name="days">限定最近 N 天（按会话创建时间），null 统计全部</param>
    Task<GlobalSessionStats> GetGlobalStatsAsync(int? days = null);

    /// <summary>
    /// 获取会话的活跃消息（未被压缩的，含 role=summary 摘要消息）
    /// </summary>
    /// <param name="sessionId">会话ID</param>
    Task<IEnumerable<SessionMessage>> GetActiveMessagesAsync(string sessionId);

    /// <summary>
    /// 将指定消息标记为已压缩（保留数据，不再进入模型上下文）
    /// </summary>
    /// <param name="sessionId">会话ID</param>
    /// <param name="messageIds">消息ID列表</param>
    Task MarkMessagesCompactedAsync(string sessionId, IEnumerable<long> messageIds);
}

/// <summary>
/// 会话信息
/// </summary>
public class SessionInfo
{
    /// <summary>
    /// 会话ID
    /// </summary>
    public string SessionId { get; set; } = "";

    /// <summary>
    /// 用户ID
    /// </summary>
    public string? UserId { get; set; }

    /// <summary>
    /// 会话标题
    /// </summary>
    public string? Title { get; set; }

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// 更新时间
    /// </summary>
    public DateTime? UpdatedAt { get; set; }

    /// <summary>
    /// 消息数量
    /// </summary>
    public int MessageCount { get; set; }

    /// <summary>
    /// 总 Token 数
    /// </summary>
    public int TotalTokens { get; set; }

    /// <summary>
    /// 自动命名（标题生成）消耗的 Token；未触发自动命名或未采集到时为 null。
    /// </summary>
    public int? TitleTokens { get; set; }

    /// <summary>
    /// 最近一次 LLM 请求的输入 Token（当前上下文占用）；未采集到时为 null。
    /// </summary>
    public int? LastInputTokens { get; set; }
}

/// <summary>
/// 会话消息
/// </summary>
public class SessionMessage
{
    /// <summary>
    /// 消息ID
    /// </summary>
    public long Id { get; set; }

    /// <summary>
    /// 会话ID
    /// </summary>
    public string SessionId { get; set; } = "";

    /// <summary>
    /// 消息角色（user, assistant, system）
    /// </summary>
    public string Role { get; set; } = "";

    /// <summary>
    /// 消息内容
    /// </summary>
    public string Content { get; set; } = "";

    /// <summary>
    /// AI 思考内容（reasoning，仅 assistant 消息可能有）
    /// </summary>
    public string? Thinking { get; set; }

    /// <summary>
    /// 附件元数据 JSON（序列化的 AttachmentInfo 数组）；无附件为 null。
    /// </summary>
    public string? Attachments { get; set; }

    /// <summary>
    /// 工具调用信息 JSON（名称/调用ID/参数）；无工具调用为 null。
    /// </summary>
    public string? ToolCalls { get; set; }

    /// <summary>
    /// 有序段落 JSON（<see cref="SessionMessageSegment"/> 数组）；无段落信息（旧数据）为 null。
    /// </summary>
    public string? Segments { get; set; }

    /// <summary>
    /// Token 数量（本轮合计；含多次 LLM 往返）
    /// </summary>
    public int? Tokens { get; set; }

    /// <summary>本轮输入 Token 合计；未采集到时为 null。</summary>
    public int? InputTokens { get; set; }

    /// <summary>本轮输入中命中供应商缓存的 Token；未采集到时为 null。</summary>
    public int? CachedInputTokens { get; set; }

    /// <summary>本轮思考（reasoning）Token；未采集到时为 null。</summary>
    public int? ReasoningTokens { get; set; }

    /// <summary>本轮输出 Token 合计；未采集到时为 null。</summary>
    public int? OutputTokens { get; set; }

    /// <summary>本轮输出中命中供应商缓存的 Token；多数供应商不提供，未采集到时为 null。</summary>
    public int? CachedOutputTokens { get; set; }

    /// <summary>最近一次 LLM 请求的输入 Token（当前上下文占用）；未采集到时为 null。</summary>
    public int? LastInputTokens { get; set; }

    /// <summary>本轮 LLM 请求次数（工具循环往返数）；未采集到时为 null。</summary>
    public int? RequestCount { get; set; }

    /// <summary>
    /// 本轮助手回复的耗时（毫秒，仅 assistant 消息可能有）
    /// </summary>
    public int? DurationMs { get; set; }

    /// <summary>
    /// 消息状态，取值见 <see cref="SessionMessageStatus"/>；<c>null</c> 表示正常完成。
    /// </summary>
    public string? Status { get; set; }

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// 单个子智能体任务在一次回合内的用量明细。
/// </summary>
/// <param name="CallId">派发该子智能体的 TaskSubAgent 调用标识（编排子智能体为节点标识）。</param>
/// <param name="Name">子智能体任务名称（TaskSubAgent 的 description；无名称时为 null）。</param>
/// <param name="InputTokens">输入 Token 合计（跨多次 LLM 往返累加）。</param>
/// <param name="CachedInputTokens">输入中命中供应商缓存的 Token。</param>
/// <param name="ReasoningTokens">思考（reasoning）Token。</param>
/// <param name="OutputTokens">输出 Token 合计。</param>
/// <param name="TotalTokens">子智能体合计 Token（缺失总额时按输入加输出）。</param>
/// <param name="RequestCount">子智能体的 LLM 请求次数。</param>
public sealed record SubAgentUsageDetails(
    string? CallId,
    string? Name,
    int InputTokens,
    int CachedInputTokens,
    int ReasoningTokens,
    int OutputTokens,
    int TotalTokens,
    int RequestCount);

/// <summary>
/// 单轮（一次用户输入到助手最终回复）的真实用量明细。
/// </summary>
/// <param name="InputTokens">输入 Token 合计（跨多次 LLM 往返累加，含子智能体）。</param>
/// <param name="CachedInputTokens">输入中命中供应商缓存的 Token（含子智能体）。</param>
/// <param name="ReasoningTokens">思考（reasoning）Token（含子智能体）。</param>
/// <param name="OutputTokens">输出 Token 合计（含子智能体）。</param>
/// <param name="CachedOutputTokens">输出中命中缓存的 Token；多数供应商不提供。</param>
/// <param name="LastInputTokens">最近一次主智能体 LLM 请求的输入 Token（当前上下文占用，不含子智能体）。</param>
/// <param name="RequestCount">本轮 LLM 请求次数（主智能体与子智能体合计）。</param>
/// <param name="SubAgents">本轮派发过的子智能体用量明细；无子智能体或旧数据时为 null。</param>
public sealed record TurnUsageDetails(
    int InputTokens,
    int CachedInputTokens,
    int ReasoningTokens,
    int OutputTokens,
    int? CachedOutputTokens = null,
    int LastInputTokens = 0,
    int RequestCount = 0,
    IReadOnlyList<SubAgentUsageDetails>? SubAgents = null);

/// <summary>
/// 可选能力：持久化单轮用量明细。
/// </summary>
/// <remarks>
/// 独立于 <see cref="ISessionManager"/>，避免所有宿主实现（含测试替身）都被迫改签名。
/// 历史提供者检测到实现时写入明细，否则退化为只写合计 <c>Tokens</c>。
/// </remarks>
public interface ISessionUsageStore
{
    /// <summary>
    /// 写入助手消息并同时持久化本轮用量明细。
    /// </summary>
    /// <param name="sessionId">会话标识。</param>
    /// <param name="role">消息角色。</param>
    /// <param name="content">正文。</param>
    /// <param name="tokens">本轮合计 Token。</param>
    /// <param name="thinking">思考内容。</param>
    /// <param name="attachments">附件元数据 JSON。</param>
    /// <param name="toolCalls">工具调用 JSON。</param>
    /// <param name="segments">有序段落 JSON。</param>
    /// <param name="durationMs">本轮耗时（毫秒）。</param>
    /// <param name="usage">用量明细。</param>
    /// <returns>落库后的消息。</returns>
    Task<SessionMessage> AddMessageWithUsageAsync(
        string sessionId,
        string role,
        string content,
        int? tokens,
        string? thinking,
        string? attachments,
        string? toolCalls,
        string? segments,
        int? durationMs,
        TurnUsageDetails usage);
}

/// <summary>
/// 会话消息状态常量。
/// </summary>
public static class SessionMessageStatus
{
    /// <summary>
    /// 轮次被中断：内容是这一轮已产出的部分，仅供历史回放。
    /// </summary>
    /// <remarks>
    /// 中断轮次不会走正常的收尾落库，内容原本只活在前端气泡里：刷新即消失，
    /// 用户重发同一句时又会从同一份历史生成内容相同的新气泡。落库时打上该状态，
    /// 历史因此成为唯一真值。进入模型上下文时由 <see cref="SessionChatHistoryProvider"/>
    /// 只回放正文并标注「本轮被中断」——工具调用没有配对结果，一律不回放。
    /// </remarks>
    public const string Interrupted = "interrupted";
}

/// <summary>
/// 会话统计信息
/// </summary>
public class SessionStats
{
    /// <summary>
    /// 总消息数
    /// </summary>
    public int TotalMessages { get; set; }

    /// <summary>
    /// 用户消息数
    /// </summary>
    public int UserMessages { get; set; }

    /// <summary>
    /// AI 消息数
    /// </summary>
    public int AssistantMessages { get; set; }

    /// <summary>
    /// 总 Token 数
    /// </summary>
    public int TotalTokens { get; set; }

    /// <summary>
    /// 平均消息长度
    /// </summary>
    public double AverageMessageLength { get; set; }
}

/// <summary>
/// 全局会话统计
/// </summary>
public class GlobalSessionStats
{
    /// <summary>
    /// 总会话数
    /// </summary>
    public int TotalSessions { get; set; }

    /// <summary>
    /// 总消息数（不含摘要消息）
    /// </summary>
    public int TotalMessages { get; set; }

    /// <summary>
    /// 总 Token 数（含摘要消息 token）
    /// </summary>
    public long TotalTokens { get; set; }

    /// <summary>
    /// 统计覆盖天数
    /// </summary>
    public int Days { get; set; }

    /// <summary>
    /// 日均 Token
    /// </summary>
    public double AverageDailyTokens { get; set; }
}
