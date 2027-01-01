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
*文件名： SessionChatHistoryProvider
*版本号： V1.0.0.0
*唯一标识：新建
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/8/7
*描述：基于 ISessionManager 的会话历史提供者
*
*****************************************************************************/
using LuBan.AIAgent.Tools.Skill;

namespace LuBan.AIAgent.Sessions;

/// <summary>
/// 基于 ISessionManager 的会话历史提供者，支持摘要压缩与 context-build 规则注入
/// </summary>
public class SessionChatHistoryProvider : ChatHistoryProvider
{
    private readonly ISessionContext _sessionContext;
    private readonly ISessionManager _sessionManager;
    private readonly IChatClient _chatClient;
    private readonly int _targetCount;
    private readonly int _threshold;
    private readonly ContextInjectBuilder _contextInjectBuilder;
    private readonly Hosting.TurnMetrics? _turnMetrics;
    private readonly DiContainer? _services;
    private string? _pendingRawUserInput;
    private IReadOnlyList<Attachments.ProcessedAttachment>? _pendingAttachments;

    /// <summary>会话消息表中承载「已加载 Skill」的专用 role。</summary>
    private const string SkillRole = "skill";

    /// <summary>用户输入中的技能引用（与输入区胶囊序列化口径一致：行首或空白后的 @id）。</summary>
    private static readonly Regex SkillMentionPattern = new(
        @"(?:^|\s)@([^\s@\\/:~<>]+)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>Skill 记录入库 JSON 口径（PascalCase，中文不转义）。</summary>
    private static readonly JsonSerializerOptions SkillJsonOptions = new()
    {
        TypeInfoResolver = new System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver(),
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    /// <summary>本会话已持久化（或本轮已识别）的 Skill Id，避免重复写库。</summary>
    private readonly HashSet<string> _persistedSkillIds = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>历史重建时，仅最近 1 轮 user 消息的图片会被重新附加；更早轮次的图片降级为占位文本（文本附件不受轮次限制）。</summary>
    private const int RecentImageReattachTurns = 1;

    /// <summary>单条 user 消息内图片重放的总字节上限（20MB），超过则本条消息的图片全部降级为占位文本。</summary>
    private const long MaxReplayImageBytes = 20L * 1024 * 1024;

    /// <summary>中断轮次回放进上下文的正文上限：只保留开头，超出部分丢弃并标注。</summary>
    private const int MaxInterruptedReplayChars = 2000;

    /// <summary>图片回退源文件时按扩展名解析真实 MIME。</summary>
    private static readonly Attachments.DefaultAttachmentProcessor _mediaTypeResolver = new();

    /// <summary>历史入库 JSON 口径：与工具返回值同字段命名、不转义中文。</summary>
    private static readonly System.Text.Json.JsonSerializerOptions HistoryJsonOptions = LuBanAgentJsonOptions.Unescaped;

    /// <summary>
    /// 创建会话历史提供者
    /// </summary>
    /// <param name="sessionContext">会话上下文（提供当前会话标识，按会话隔离）</param>
    /// <param name="sessionManager">会话管理器</param>
    /// <param name="chatClient">聊天客户端，用于摘要压缩</param>
    /// <param name="targetCount">摘要压缩的目标消息条数</param>
    /// <param name="threshold">触发摘要压缩的冗余阈值</param>
    /// <param name="ruleEngine">规则引擎，用于 context-build 规则注入（可为 null）</param>
    /// <param name="services">当前作用域服务提供者，供规则惰性解析作用域服务（可为 null）</param>
    public SessionChatHistoryProvider(
        ISessionContext sessionContext,
        ISessionManager sessionManager,
        IChatClient chatClient,
        int targetCount = 20,
        int threshold = 10,
        RuleEngine? ruleEngine = null,
        DiContainer? services = null)
        : base(null, null, null)
    {
        _sessionContext = sessionContext;
        _sessionManager = sessionManager;
        _chatClient = chatClient;
        _targetCount = targetCount;
        _threshold = threshold;
        _contextInjectBuilder = new ContextInjectBuilder(ruleEngine, services);
        _services = services;
        // 用量与耗时采集器（可选）：与 AgentHost 同 scope，取不到时退回文本估算
        _turnMetrics = services?.GetService<Hosting.TurnMetrics>();
    }

    /// <summary>
    /// 构建当前会话的聊天历史，包含对话摘要与 context-build 规则注入消息
    /// </summary>
    /// <param name="context">调用上下文</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>聊天消息列表</returns>
    protected override async ValueTask<IEnumerable<ChatMessage>> ProvideChatHistoryAsync(
        InvokingContext context, CancellationToken cancellationToken = default)
    {
        var sessionId = _sessionContext.SessionId;
        if (string.IsNullOrEmpty(sessionId))
            return Array.Empty<ChatMessage>();

        var active = (await _sessionManager.GetActiveMessagesAsync(sessionId)).ToList();

        // 分离摘要消息、已加载 Skill 记录与正文消息（摘要在库中按 CreateTime 排序，位置不固定；
        // Skill 记录以专用 role="skill" 持久化，不进入正文历史也不参与摘要压缩）。
        // 中断轮次保留在序列里：整条丢弃会留下「用户说了话、助手没回」的悬空轮次，
        // 重发「继续」时模型只能把同一段内容从头再跑一遍；改由 BuildHistoryAsync 转成带中断标记的 assistant 消息。
        var summaries = active.Where(m => m.Role == "summary").OrderByDescending(m => m.Id).ToList();
        var persistedSkills = active.Where(m => m.Role == SkillRole).ToList();
        var messages = active.Where(m => m.Role != "summary" && m.Role != SkillRole).ToList();
        SessionMessage? latestSummary = summaries.FirstOrDefault();

        // context-build 规则注入（如记忆召回），仅消费 Inject，忽略 Allow。
        // 必须先于空历史判断：新会话首轮无消息时也要能召回长期记忆。
        var lastUserText = context.RequestMessages?.LastOrDefault(m => m.Role == ChatRole.User)?.Text;
        var recallMessages = (await _contextInjectBuilder.BuildAsync(lastUserText))
            .Select(s => new ChatMessage(ChatRole.System, s))
            .ToList();

        // 已加载 Skill：恢复库中记录并识别本轮输入里的 @skillId（新识别的补写 role="skill"），
        // 每轮都以 System 消息注入，避免技能模板在下一轮丢失。
        var skillMessages = await LoadSkillMessagesAsync(sessionId, persistedSkills, lastUserText);

        // 无历史消息：仍返回已加载 Skill 与召回内容
        if (active.Count == 0)
        {
            var emptyFeed = new List<ChatMessage>();
            emptyFeed.AddRange(skillMessages);
            emptyFeed.AddRange(recallMessages);
            return emptyFeed;
        }

        var history = await BuildHistoryAsync(messages, cancellationToken);

        if (history.Count > _targetCount + _threshold)
        {
            try
            {
                // 旧摘要必须进入本轮压缩输入：否则第二次压缩后旧摘要内容既不在输入里、也不在新摘要里，会被永久丢弃。
                // 用 User 角色而不是 System：摘要器会把 System 消息原样前置保留、不交给摘要模型，
                // 只有普通消息才会被归约进新摘要。
                // 历史上可能因「写摘要成功、归档失败」残留多条活跃摘要，全部并入归约输入，避免只继承最新一条。
                var oldSummaryText = string.Join(
                    "\n\n",
                    summaries.Select(s => s.Content).Where(c => !string.IsNullOrWhiteSpace(c)));
                var hasOldSummary = oldSummaryText.Length > 0;
                var reducerInput = new List<ChatMessage>(history.Count + 1);
                if (hasOldSummary)
                    reducerInput.Add(new ChatMessage(ChatRole.User, "[已有对话摘要] " + oldSummaryText));
                reducerInput.AddRange(history);

#pragma warning disable MEAI001
                var reducer = new SummarizingChatReducer(_chatClient, _targetCount, _threshold);
#pragma warning restore MEAI001
                var reduced = (await reducer.ReduceAsync(reducerInput, cancellationToken)).ToList();

                if (reduced.Count > 0 && reduced.Count < reducerInput.Count)
                {
                    // 输出尾部是 history 中原样保留的实例，头部则是新摘要；旧摘要以 User 消息参与归约，
                    // 不会再以 System 消息被原样回显。
                    // 按引用定位尾部起点，避免把头部新摘要算进保留条数、进而多归档 messages 尾部消息。
                    var tailStart = reduced.Count;
                    for (var i = 0; i < reduced.Count; i++)
                    {
                        if (history.Any(h => ReferenceEquals(h, reduced[i])))
                        {
                            tailStart = i;
                            break;
                        }
                    }

                    // 理论上尾部必然命中 history 实例；未命中时退回“头部仅一条摘要”的旧口径，避免把全部消息误归档。
                    if (tailStart >= reduced.Count)
                        tailStart = reduced.Count > 0 ? 1 : 0;

                    var keptCount = Math.Min(reduced.Count - tailStart, messages.Count);
                    var keptTail = messages.Skip(messages.Count - keptCount).ToList();
                    var compactedIds = messages.Take(messages.Count - keptCount).Select(m => m.Id)
                        .Concat(summaries.Select(s => s.Id))
                        .ToList();

                    // 旧摘要已作为普通消息进入归约输入，新摘要本身即覆盖旧事实；
                    // 没产出新摘要时直接放弃本次压缩：旧摘要与正文都保持活跃，
                    // 避免「无摘要或空摘要 + 归档」把历史静默裁掉。
                    var summaryText = reduced.Take(tailStart)
                        .LastOrDefault(x => x.Role != ChatRole.System)?.Text ?? "";

                    // 先写摘要、后归档：反序执行时若归档成功而写摘要失败，历史会被永久裁掉且无摘要兜底。
                    // 摘要为空时直接放弃本次压缩，避免「空摘要 + 归档」把历史静默裁掉。
                    if (!string.IsNullOrWhiteSpace(summaryText))
                    {
                        await _sessionManager.AddMessageAsync(sessionId, "summary", summaryText, EstimateTokens(summaryText));
                        await _sessionManager.MarkMessagesCompactedAsync(sessionId, compactedIds);

                        latestSummary = new SessionMessage { Id = long.MaxValue, Role = "summary", Content = summaryText };
                        history = await BuildHistoryAsync(keptTail, cancellationToken);
                    }
                }
            }
            catch (Exception ex)
            {
                var info = ApiErrorClassifier.Classify(ex, cancellationToken.IsCancellationRequested);
                if (info.Category == AgentApiErrorCategory.Canceled)
                    throw;

                // 压缩失败不打断主对话：跳过压缩，用未压缩历史继续
                Logger.Warn($"历史摘要压缩失败（{info.Category}），已跳过压缩继续对话", ex);
            }
        }

        var feed = new List<ChatMessage>();
        if (latestSummary != null && !string.IsNullOrWhiteSpace(latestSummary.Content))
            feed.Add(new ChatMessage(ChatRole.System, "[对话摘要] " + latestSummary.Content));
        feed.AddRange(skillMessages);
        feed.AddRange(recallMessages);
        feed.AddRange(history);
        return feed;
    }

    /// <summary>
    /// 将本轮对话的用户输入与助手回复持久化到会话
    /// </summary>
    /// <param name="context">调用完成后的上下文</param>
    /// <param name="cancellationToken">取消令牌</param>
    protected override async ValueTask StoreChatHistoryAsync(
        InvokedContext context, CancellationToken cancellationToken = default)
    {
        // 先取走并清空挂起状态：即便本轮早退也必须清空，避免污染下一轮
        var pending = _pendingAttachments;
        _pendingAttachments = null;
        var pendingRawInput = _pendingRawUserInput;
        _pendingRawUserInput = null;

        var sessionId = _sessionContext.SessionId;
        if (string.IsNullOrEmpty(sessionId))
            return;

        // RequestMessages 仅含本轮新输入。本轮若带附件，LuBanAgent 已无条件写入原始输入，
        // 因此这里拿到的是纯用户输入；附件正文完全由下方快照重建，不会与正文重复入库。
        var newUserText = pendingRawInput;
        newUserText ??= context.RequestMessages
            .LastOrDefault(m => m.Role == ChatRole.User)?.Text;

        string? attachmentsJson = null;
        if (pending is { Count: > 0 })
        {
            var records = new List<AttachmentRecord>(pending.Count);
            foreach (var a in pending)
            {
                var record = new AttachmentRecord
                {
                    FileName = a.Info.FileName,
                    MediaType = a.Info.MediaType,
                    FileSize = a.Info.FileSize,
                    SourcePath = a.Info.SourcePath,
                    Kind = a.Info.Kind.ToString(),
                    IsLargeText = a.IsLargeText
                };

                switch (a.Content)
                {
                    // 文本：快照正文（大文本即指引文本），回放不再读源文件，>50KB 也保持“仅指引”
                    case TextContent tc:
                        record.TextPayload = tc.Text;
                        break;
                    // 图片：把“实际发送的字节”（缩放/重编码后的 DataContent）落到临时文件，
                    // 回放直接读它，既避免重读原始大图，也保证 MediaType 与字节真实格式一致
                    case DataContent dc when a.Info.Kind == Attachments.AttachmentKind.Image:
                        record.MediaType = dc.MediaType ?? record.MediaType;
                        try
                        {
                            record.ProcessedPath = await SaveProcessedImageAsync(dc, cancellationToken).ConfigureAwait(false);
                        }
                        catch (Exception ex) when (ex is not OperationCanceledException)
                        {
                            // 落盘失败不阻断本轮持久化：回放退化为读取源文件
                            Logger.Warn($"附件处理结果临时文件写入失败，回放将回退源文件: {ex.Message}", ex);
                        }
                        break;
                }

                records.Add(record);
            }
            attachmentsJson = System.Text.Json.JsonSerializer.Serialize(records, LuBanAgentJsonOptions.UnescapedPascalCase);
        }

        if (!string.IsNullOrWhiteSpace(newUserText) || attachmentsJson != null)
        {
            await _sessionManager.AddMessageAsync(sessionId, "user", newUserText ?? "", EstimateTokens(newUserText ?? ""), attachments: attachmentsJson);
        }

        // 模型本轮通过 Skill 工具加载的技能同样落库，下一轮继续以 System 消息注入
        await PersistToolLoadedSkillsAsync(sessionId, context.ResponseMessages);

        if (context.ResponseMessages == null) return;

        // 段落是正文与思考的唯一真相源：先按顺序合并同类型段并逐段收拢碎片空行，
        // 再由它拼出 Content 列与思考列，三处口径天然一致（跨 Content 边界的空行也能处理）。
        var segments = BuildSegments(context.ResponseMessages);
        var responseText = string.Concat(segments.Where(s => s.Kind == SegmentKinds.Text).Select(s => s.Text));
        var thinkingText = string.Concat(segments.Where(s => s.Kind == SegmentKinds.Thinking).Select(s => s.Text));
        var segmentsJson = segments.Count == 0
            ? null
            : System.Text.Json.JsonSerializer.Serialize(segments, HistoryJsonOptions);
        // 提取本轮工具调用（名称/调用ID/参数），持久化以便事后定位"模型漏传参数"等调用问题
        var toolCallsJson = SerializeToolCalls(context.ResponseMessages);
        if (!string.IsNullOrWhiteSpace(responseText))
        {
            // 真实用量优先：本轮采集到 usage 时用其 token 与耗时；否则退回文本估算（耗时仍可用）
            var metrics = _turnMetrics is { HasUsage: true } ? _turnMetrics : null;
            var tokens = metrics is not null ? (int)metrics.TotalTokens : EstimateTokens(responseText);
            var durationMs = _turnMetrics?.ElapsedMs;

            // 明细（输入/缓存/思考/输出）只在存储实现支持时落库；不支持时保持只写合计，避免接口破坏
            if (metrics is not null && _sessionManager is ISessionUsageStore usageStore)
            {
                var subAgents = await MergeSubAgentUsagesFromLedgerAsync(sessionId, metrics);
                await usageStore.AddMessageWithUsageAsync(
                    sessionId, "assistant", responseText, tokens, thinkingText,
                    attachments: null, toolCalls: toolCallsJson, segments: segmentsJson, durationMs: durationMs,
                    new TurnUsageDetails(
                        (int)metrics.InputTokens,
                        (int)metrics.CachedInputTokens,
                        (int)metrics.ReasoningTokens,
                        (int)metrics.OutputTokens,
                        LastInputTokens: (int)metrics.LastInputTokens,
                        RequestCount: metrics.RequestCount,
                        SubAgents: subAgents.Count > 0 ? subAgents : null)).ConfigureAwait(false);
            }
            else
            {
                await _sessionManager.AddMessageAsync(sessionId, "assistant", responseText, tokens, thinkingText, toolCalls: toolCallsJson, segments: segmentsJson, durationMs: durationMs).ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// 合并回合采集器与台账的子智能体用量明细，供落库快照使用。
    /// </summary>
    /// <param name="sessionId">会话标识。</param>
    /// <param name="metrics">回合级用量采集器。</param>
    /// <returns>合并后的明细；两边都无内容时为空集合。</returns>
    /// <remarks>
    /// 台账逐次上报独立落库，是崩溃/收口强杀后仍可查的权威来源；回合采集器在每次上报时
    /// 同步累加，台账写入异步可能滞后一笔——同一回合内内存视图恒不旧于台账，
    /// 故按调用标识并集合并、同键冲突以内存为准，台账只补内存缺失的条目。
    /// </remarks>
    private async Task<IReadOnlyList<SubAgentUsageDetails>> MergeSubAgentUsagesFromLedgerAsync(
        string sessionId, Hosting.TurnMetrics metrics)
    {
        var inMemory = metrics.SubAgentUsages;
        try
        {
            if (_sessionManager is not ISubAgentUsageQuery query
                || metrics.TurnStartedAt == DateTime.MinValue)
            {
                return inMemory;
            }

            var ledgerRows = await query.GetTurnUsagesAsync(sessionId, metrics.TurnStartedAt).ConfigureAwait(false);
            if (ledgerRows.Count == 0) return inMemory;

            var byCallId = inMemory.Where(x => !string.IsNullOrEmpty(x.CallId))
                .ToDictionary(x => x.CallId!, StringComparer.Ordinal);
            // 无调用标识的内存条目（理论不存在）原样保留，避免被台账合并吞掉
            var merged = inMemory.Where(x => string.IsNullOrEmpty(x.CallId)).ToList();
            foreach (var row in ledgerRows)
            {
                if (string.IsNullOrEmpty(row.CallId)) continue;
                // 内存为准：台账只补缺（台账写入异步滞后，覆盖同键会把最新累计替换成旧值）
                if (!byCallId.ContainsKey(row.CallId))
                {
                    byCallId[row.CallId] = row;
                }
            }

            merged.AddRange(byCallId.Values);
            return merged;
        }
        catch (Exception ex)
        {
            // 台账查询失败不阻断落库：退回内存明细
            Logger.Warn($"子智能体用量台账查询失败，退回内存明细: {ex.Message}");
            return inMemory;
        }
    }

    /// <summary>
    /// 设置本轮待持久化的原始用户输入。检索注入场景下由外层调用，
    /// 覆盖膨胀后的输入，确保历史库仅保存用户原始问题。
    /// 消费完后自动清空。
    /// </summary>
    /// <param name="rawUserInput">用户原始输入。</param>
    public void SetPendingRawUserInput(string? rawUserInput)
    {
        _pendingRawUserInput = rawUserInput;
    }

    /// <summary>
    /// 设置本轮待持久化的附件（由 <c>LuBanAgent</c> 在发起请求前注入），消费后自动清空。
    /// </summary>
    /// <param name="attachments">已处理的附件列表；传空列表表示清除残留状态。</param>
    public void SetPendingAttachments(IReadOnlyList<Attachments.ProcessedAttachment> attachments)
    {
        _pendingAttachments = attachments.Count > 0 ? attachments : null;
    }

    /// <summary>
    /// 载入会话中已持久化的 Skill，并识别当前用户输入里的 @skillId（输入区技能胶囊序列化形式），
    /// 新识别到的 Skill 以 role="skill" 写入会话消息表并在本轮一并注入。
    /// </summary>
    private async Task<List<ChatMessage>> LoadSkillMessagesAsync(
        string sessionId, IReadOnlyList<SessionMessage> persistedSkills, string? userText)
    {
        var entries = new List<SkillDetail>();
        _persistedSkillIds.Clear();

        foreach (var row in persistedSkills)
        {
            var detail = DeserializeSkill(row.Content);
            if (detail != null && _persistedSkillIds.Add(detail.Id))
                entries.Add(detail);
        }

        foreach (var detail in ResolveMentionedSkills(userText))
        {
            if (!_persistedSkillIds.Add(detail.Id))
                continue;

            await PersistSkillAsync(sessionId, detail);
            entries.Add(detail);
        }

        return entries.Select(detail => new ChatMessage(ChatRole.System, RenderSkillPrompt(detail))).ToList();
    }

    /// <summary>
    /// 识别用户文本中的 @skillId 引用（与输入区胶囊序列化口径一致），解析为 Skill 详情。
    /// </summary>
    private List<SkillDetail> ResolveMentionedSkills(string? userText)
    {
        var result = new List<SkillDetail>();
        if (string.IsNullOrWhiteSpace(userText))
            return result;

        var registry = _services?.GetService<SkillRegistry>();
        if (registry == null)
            return result;

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match match in SkillMentionPattern.Matches(userText))
        {
            var token = match.Groups[1].Value;
            if (!seen.Add(token))
                continue;

            var detail = ResolveSkillDetail(registry, token);
            if (detail != null)
                result.Add(detail);
        }

        return result;
    }

    /// <summary>
    /// 按 Skill 工具同口径解析指定 Id 的 Skill 详情（模板替换 {input}、附带目录与附属文件）。
    /// </summary>
    private static SkillDetail? ResolveSkillDetail(SkillRegistry registry, string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return null;

        var result = new SkillToolGroup(registry, new SkillToolOptions()).UseSkillAsync(id);
        return result.IsSuccess ? result.Data : null;
    }

    /// <summary>将 Skill 详情以 role="skill" 持久化到会话消息表；写库失败不打断当前回合。</summary>
    private async Task PersistSkillAsync(string sessionId, SkillDetail detail)
    {
        try
        {
            var payload = JsonSerializer.Serialize(detail, SkillJsonOptions);
            await _sessionManager.AddMessageAsync(
                sessionId, SkillRole, payload, EstimateTokens(detail.PromptTemplate)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // 本轮仍会注入该 Skill；移除去重标记，后续轮次可重试落库
            _persistedSkillIds.Remove(detail.Id);
            Logger.Warn($"持久化 Skill 记录失败，本轮仍注入但不跨轮保存：sessionId={sessionId}, skill={detail.Id}", ex);
        }
    }

    private static SkillDetail? DeserializeSkill(string? payload)
    {
        if (string.IsNullOrWhiteSpace(payload))
            return null;

        try
        {
            var detail = JsonSerializer.Deserialize<SkillDetail>(payload, SkillJsonOptions);
            return string.IsNullOrEmpty(detail?.Id) || string.IsNullOrEmpty(detail.PromptTemplate)
                ? null
                : detail;
        }
        catch (JsonException ex)
        {
            Logger.Warn("会话中持久化的 Skill 记录解析失败，已忽略", ex);
            return null;
        }
    }

    /// <summary>
    /// 扫描本轮响应里的 Skill 工具调用，把加载的 Skill 以 role="skill" 持久化（已存在的跳过）。
    /// </summary>
    private async Task PersistToolLoadedSkillsAsync(string sessionId, IEnumerable<ChatMessage>? responseMessages)
    {
        if (responseMessages == null)
            return;

        var registry = _services?.GetService<SkillRegistry>();
        if (registry == null)
            return;

        foreach (var call in responseMessages
                     .SelectMany(m => m.Contents?.OfType<FunctionCallContent>() ?? Enumerable.Empty<FunctionCallContent>()))
        {
            if (!string.Equals(call.Name, "Skill", StringComparison.OrdinalIgnoreCase))
                continue;

            if (call.Arguments == null || !call.Arguments.TryGetValue("id", out var raw))
                continue;

            var id = raw is JsonElement element && element.ValueKind == JsonValueKind.String
                ? element.GetString()
                : raw?.ToString();

            var detail = ResolveSkillDetail(registry, id);
            if (detail == null || !_persistedSkillIds.Add(detail.Id))
                continue;

            await PersistSkillAsync(sessionId, detail);
        }
    }

    /// <summary>把 Skill 详情渲染为注入模型的 System 消息正文。</summary>
    private static string RenderSkillPrompt(SkillDetail detail)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"[已加载 Skill：{detail.Name}（{detail.Id}）]");
        sb.AppendLine("以下是该 Skill 的完整指令模板，在本会话后续轮次中持续有效，请严格按其流程执行，直至当前任务完成：");
        sb.AppendLine(detail.PromptTemplate);
        if (!string.IsNullOrWhiteSpace(detail.SkillDirectory))
        {
            sb.AppendLine();
            sb.AppendLine($"技能目录：{detail.SkillDirectory}");
            if (detail.Files is { Count: > 0 })
                sb.AppendLine($"附属文件（相对技能目录）：{string.Join("、", detail.Files)}");
        }

        return sb.ToString().TrimEnd();
    }

    /// <summary>
    /// 按“从最新往旧”的 user 轮次计数重建历史；图片仅最近一轮重新附加，更早轮次降级为占位文本，
    /// 文本附件不受轮次限制、始终按快照重放。
    /// </summary>
    private async Task<List<ChatMessage>> BuildHistoryAsync(
        IReadOnlyList<SessionMessage> messages, CancellationToken ct)
    {
        var result = new List<ChatMessage>(messages.Count);
        var userTurnsFromEnd = 0;
        for (var i = messages.Count - 1; i >= 0; i--)
        {
            var m = messages[i];
            var isUser = m.Role == "user";
            if (isUser) userTurnsFromEnd++;
            result.Insert(0, await RebuildMessageAsync(m, isUser, userTurnsFromEnd, ct));
        }
        return result;
    }

    private async Task<ChatMessage> RebuildMessageAsync(
        SessionMessage m, bool isUser, int userTurnsFromEnd, CancellationToken ct)
    {
        // 中断轮次：只回放正文，并在尾部标注本轮被截断；工具调用没有配对结果，一律不带进上下文
        if (IsInterrupted(m))
            return new ChatMessage(ChatRole.Assistant, BuildInterruptedReplay(m.Content));

        var role = MapRole(m.Role);
        if (!isUser || string.IsNullOrWhiteSpace(m.Attachments))
            return new ChatMessage(role, m.Content);

        List<AttachmentRecord>? records;
        try { records = System.Text.Json.JsonSerializer.Deserialize<List<AttachmentRecord>>(m.Attachments); }
        catch { records = null; }
        if (records is not { Count: > 0 })
            return new ChatMessage(role, m.Content);

        var contents = new List<AIContent>();
        if (!string.IsNullOrEmpty(m.Content))
            contents.Add(new TextContent(m.Content));

        // 图片重放需读回字节：仅最近一轮重放，更早轮次降级为占位文本，控制内存占用。
        var replayImages = userTurnsFromEnd <= RecentImageReattachTurns;
        // 单条消息内图片总量保护：按记录的文件大小求和，超过上限时本条消息的图片全部降级为占位文本。
        var imagesOversized = records
            .Where(r => string.Equals(r.Kind, "Image", StringComparison.OrdinalIgnoreCase))
            .Sum(r => r.FileSize) > MaxReplayImageBytes;

        foreach (var r in records)
        {
            var isImage = string.Equals(r.Kind, "Image", StringComparison.OrdinalIgnoreCase);

            if (isImage)
            {
                if (!replayImages)
                {
                    contents.Add(new TextContent($"[历史图片: {r.FileName}]"));
                    continue;
                }

                if (imagesOversized)
                {
                    contents.Add(new TextContent($"[图片过大，已省略: {r.FileName}]"));
                    continue;
                }

                try
                {
                    var resolved = ResolveReadableImage(r);
                    if (resolved == null)
                    {
                        contents.Add(new TextContent($"[附件: {r.FileName} - 文件已不存在]"));
                        continue;
                    }
                    var (path, mediaType) = resolved.Value;
                    contents.Add(new DataContent(await File.ReadAllBytesAsync(path, ct).ConfigureAwait(false), mediaType));
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    contents.Add(new TextContent($"[附件: {r.FileName} - 读取失败]"));
                }

                continue;
            }

            // 文本附件始终用快照正文重放，不重读源文件：既避免重复内联，也保证 >50KB 仍是“仅指引”
            if (r.TextPayload == null)
            {
                contents.Add(new TextContent($"[附件: {r.FileName} - 内容缺失]"));
                continue;
            }
            contents.Add(new TextContent(r.TextPayload));
        }

        return new ChatMessage(role, contents);
    }

    /// <summary>
    /// 图片回放取数：优先处理结果临时文件（MediaType 已准确），其次回退源文件并按扩展名重解析类型。
    /// </summary>
    private static (string Path, string MediaType)? ResolveReadableImage(AttachmentRecord r)
    {
        if (!string.IsNullOrEmpty(r.ProcessedPath) && File.Exists(r.ProcessedPath))
            return (r.ProcessedPath, r.MediaType);
        if (!string.IsNullOrEmpty(r.SourcePath) && File.Exists(r.SourcePath))
            return (r.SourcePath, _mediaTypeResolver.ResolveMediaType(r.SourcePath));
        return null;
    }

    /// <summary>
    /// 把图片处理结果写入临时文件，供历史回放读取，避免回放时重读原始大图。
    /// </summary>
    private static async Task<string> SaveProcessedImageAsync(DataContent content, CancellationToken ct)
    {
        var dir = LuBan.Common.IO.TempDirectory.GetTempDir();
        Directory.CreateDirectory(dir);
        var ext = content.MediaType switch
        {
            "image/png" => ".png",
            "image/jpeg" => ".jpg",
            "image/webp" => ".webp",
            "image/gif" => ".gif",
            "image/bmp" => ".bmp",
            "image/tiff" => ".tiff",
            _ => ".img"
        };
        var path = Path.Combine(dir, Guid.NewGuid().ToString("N") + ext);
        await File.WriteAllBytesAsync(path, content.Data.ToArray(), ct).ConfigureAwait(false);
        return path;
    }

    /// <summary>
    /// 提取本轮响应中的工具调用信息（名称/调用ID/参数），序列化为 JSON 供持久化诊断。
    /// </summary>
    private static string? SerializeToolCalls(IEnumerable<ChatMessage>? responseMessages)
    {
        if (responseMessages == null)
            return null;

        var calls = responseMessages
            .SelectMany(m => m.Contents?.OfType<FunctionCallContent>() ?? Enumerable.Empty<FunctionCallContent>())
            .Select(c => new
            {
                name = c.Name,
                callId = c.CallId,
                arguments = c.Arguments == null ? null : System.Text.Json.JsonSerializer.Serialize(c.Arguments, HistoryJsonOptions)
            })
            .ToList();

        return calls.Count == 0 ? null : System.Text.Json.JsonSerializer.Serialize(calls, HistoryJsonOptions);
    }

    /// <summary>
    /// 提取本轮响应的有序段落（思考 / 正文 / 工具调用按 Contents 原始顺序），
    /// 逐段收拢碎片空行；正文列与思考列由这些段落拼接得出。
    /// </summary>
    /// <param name="responseMessages">本轮响应消息。</param>
    private List<SessionMessageSegment> BuildSegments(IEnumerable<ChatMessage>? responseMessages)
    {
        var segments = new List<SessionMessageSegment>();
        if (responseMessages == null)
            return segments;

        // 思考区间耗时按发生顺序与段落一一对应（Frame 侧与段落侧都按「连续同类型合并」口径）
        var thinkingDurations = _turnMetrics?.ThinkingDurationsMs;
        var thinkingIndex = 0;
        foreach (var message in responseMessages)
        {
            if (message.Contents == null)
                continue;

            foreach (var content in message.Contents)
            {
                switch (content)
                {
                    // 思考与正文按到达顺序落段；相邻同类型合并，避免把流式增量切成碎片
                    case TextReasoningContent reasoning when !string.IsNullOrEmpty(reasoning.Text):
                    {
                        var merged = AppendTextSegment(segments, SegmentKinds.Thinking, reasoning.Text);
                        if (!merged)
                        {
                            var durationMs = thinkingDurations is { } durations && thinkingIndex < durations.Count
                                ? durations[thinkingIndex]
                                : (int?)null;
                            thinkingIndex++;
                            if (durationMs is > 0)
                                segments[^1] = segments[^1] with { DurationMs = durationMs };
                        }

                        break;
                    }

                    case TextContent text when !string.IsNullOrEmpty(text.Text):
                        AppendTextSegment(segments, SegmentKinds.Text, text.Text);
                        break;

                    case FunctionCallContent call:
                        {
                            var outcome = _turnMetrics?.GetToolOutcome(call.CallId);
                            segments.Add(new SessionMessageSegment
                            {
                                Kind = SegmentKinds.Tool,
                                Name = call.Name,
                                CallId = call.CallId,
                                Arguments = call.Arguments == null ? null : System.Text.Json.JsonSerializer.Serialize(call.Arguments, HistoryJsonOptions),
                                DurationMs = _turnMetrics?.GetToolDurationMs(call.CallId),
                                Status = outcome?.Status,
                                Error = outcome?.Error
                            });
                            break;
                        }
                }
            }
        }

        // 逐段独立判定：一段回复只被切了几处时，整段判定会漏；按段各自收拢后，
        // 正文列与思考列再由这些段落拼接，三处口径天然一致。
        for (var i = 0; i < segments.Count; i++)
        {
            if (segments[i].Kind is SegmentKinds.Text or SegmentKinds.Thinking
                && segments[i].Text is { Length: > 0 } segmentText)
                segments[i] = segments[i] with { Text = FragmentedTextNormalizer.Normalize(segmentText) };
        }

        return segments;
    }

    /// <summary>追加文本段落；与末段同类型时并入，保持「一段连续的思考 / 正文」。</summary>
    /// <returns>是否并入已有段落（false 表示新开了一段）。</returns>
    private static bool AppendTextSegment(List<SessionMessageSegment> segments, string kind, string text)
    {
        if (segments.Count > 0 && segments[^1].Kind == kind)
        {
            segments[^1] = segments[^1] with { Text = segments[^1].Text + text };
            return true;
        }

        segments.Add(new SessionMessageSegment { Kind = kind, Text = text });
        return false;
    }

    // CJK 按 1 字符 1 token、其余 4 字符 1 token：与宿主预算口径一致。
    // 原来的 len/4 会把中文历史低估约 4 倍，条数压缩的估算因此失真。
    private static int EstimateTokens(string text)
        => Math.Max(1, Hosting.TokenEstimation.EstimateTokens(text));

    /// <summary>是否为被中断的轮次（只落库了部分输出）。</summary>
    private static bool IsInterrupted(SessionMessage message)
        => string.Equals(message.Status, SessionMessageStatus.Interrupted, StringComparison.Ordinal);

    /// <summary>
    /// 把中断轮次重建为 assistant 消息：保留中断前已输出的正文，尾部标注「本轮被截断、工具结果未知」。
    /// 目的是让模型接着往下写，而不是拿同一份历史从头重跑；工具调用不回放，避免出现没有结果的孤立调用。
    /// </summary>
    private static string BuildInterruptedReplay(string? content)
    {
        const string tail = "\n\n[本轮回复被中断] 以上内容在中断（用户停止或连接断开）时被截断，本轮并未完成；"
            + "其中提到的工具调用结果未知，不要假定已经成功。";

        var text = content?.Trim() ?? "";
        if (text.Length == 0)
            return "[本轮回复被中断] 上一轮在产出正文前就被中断（用户停止或连接断开），若其中有工具调用，其结果未知。";

        if (text.Length > MaxInterruptedReplayChars)
        {
            // 别把代理对劈成两半，否则会产出非法 UTF-16
            var cut = MaxInterruptedReplayChars;
            if (char.IsHighSurrogate(text[cut - 1])) cut--;
            text = text[..cut] + "\n（后续内容被截断）";
        }

        return text + tail;
    }

    private static ChatRole MapRole(string role) => role switch
    {
        "user" => ChatRole.User,
        "assistant" => ChatRole.Assistant,
        "system" => ChatRole.System,
        _ => ChatRole.Assistant
    };
}
