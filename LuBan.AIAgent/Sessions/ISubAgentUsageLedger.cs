/****************************************************************************
  _           ____                ______                     __          __        _
 | |         |  _ \              |  ____|                    \ \        / /       | |
 | |    _   _| |_) | __ _ _ __   | |__ _ __ __ _ _ __ ___   __\ \  /\  / /__  _ __| | __
 | |___| |_| | |_) | (_| | | | |_| |  | | | (_| | '_ \ / _ \ \/  \/ / (_) | |__| |/ /
 | |   |  __/| |   | | | | | | | | __/| |_| | | | | | | | \  /\  / (_) | |  |   <
 |_|   \___||_|   |_| |_|_| |_| \___|\___|_|_|_|_| |_| |_|  \/  \/ \___/|_|  |_|\_\
*Copyright @ yswenli All Rights Reserved.
*CLR版本： .net10.0
*机器名称：Walle
*公司名称：Walle
*命名空间：LuBan.AIAgent.Sessions
*文件名： ISubAgentUsageLedger
*版本号： V1.0.0.0
*唯一标识：2e8f4c1b-9d37-4e5a-b6c8-14f7a902d3e5
*当前的用户域：WALLE
*创建人：yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2027/1/2
*描述：子智能体用量台账（独立落库）：写入与回合归属查询
*
*****************************************************************************/

namespace LuBan.AIAgent.Sessions;

/// <summary>
/// 一次子智能体派发的累计用量快照（台账行口径，逐次上报时整体替换）。
/// </summary>
/// <param name="CallId">派发该子智能体的 TaskSubAgent 调用标识（编排子智能体为节点标识）。</param>
/// <param name="Name">子智能体任务名称（TaskSubAgent 的 description；无名称时为 null）。</param>
/// <param name="TurnStartedAt">归属回合的开始时刻（采集器 BeginTurn 落定）；回合归属键。</param>
/// <param name="InputTokens">输入 Token 合计。</param>
/// <param name="CachedInputTokens">输入命中缓存 Token。</param>
/// <param name="ReasoningTokens">思考 Token。</param>
/// <param name="OutputTokens">输出 Token 合计。</param>
/// <param name="TotalTokens">合计 Token。</param>
/// <param name="RequestCount">LLM 请求次数。</param>
public sealed record SubAgentUsageRecord(
    string? CallId,
    string? Name,
    DateTime TurnStartedAt,
    int InputTokens,
    int CachedInputTokens,
    int ReasoningTokens,
    int OutputTokens,
    int TotalTokens,
    int RequestCount);

/// <summary>
/// 子智能体用量台账写入：每次上报做按（会话 + 调用标识）的整体替换（最新累计值），崩溃/收口不丢已完成的轮次。
/// </summary>
/// <remarks>
/// 会话归属由实现方从回合作用域解析（调用链上有会话上下文）；无会话归属时实现方自行忽略。
/// 实现必须自行容错：上报失败只记日志，不得打断模型调用链。
/// </remarks>
public interface ISubAgentUsageRecorder
{
    /// <summary>记录一次子智能体用量快照（累计值整体替换，乱序到达时不得回退）。</summary>
    /// <param name="record">用量快照。</param>
    Task RecordAsync(SubAgentUsageRecord record);
}

/// <summary>
/// 子智能体用量台账查询：取归属指定回合的全部派发用量（落库合并用）。
/// </summary>
public interface ISubAgentUsageQuery
{
    /// <summary>取归属指定回合的子智能体用量明细（按台账更新时间与回合开始键归属）。</summary>
    /// <param name="sessionId">会话标识。</param>
    /// <param name="turnStartedAt">回合开始时刻（与写入侧同源值）。</param>
    /// <returns>该回合的派发用量明细；无记录时为空集合。</returns>
    Task<IReadOnlyList<SubAgentUsageDetails>> GetTurnUsagesAsync(string sessionId, DateTime turnStartedAt);
}

/// <summary>
/// 不支持台账的宿主使用的空实现：写入直接忽略，查询返回空集合（HTTP 客户端侧数据在服务端）。
/// </summary>
public sealed class NullSubAgentUsageLedger : ISubAgentUsageRecorder, ISubAgentUsageQuery
{
    /// <summary>共享实例。</summary>
    public static readonly NullSubAgentUsageLedger Instance = new();

    private NullSubAgentUsageLedger()
    {
    }

    /// <inheritdoc />
    public Task RecordAsync(SubAgentUsageRecord record) => Task.CompletedTask;

    /// <inheritdoc />
    public Task<IReadOnlyList<SubAgentUsageDetails>> GetTurnUsagesAsync(string sessionId, DateTime turnStartedAt)
        => Task.FromResult<IReadOnlyList<SubAgentUsageDetails>>(Array.Empty<SubAgentUsageDetails>());
}
