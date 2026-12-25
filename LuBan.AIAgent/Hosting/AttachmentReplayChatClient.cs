/****************************************************************************
  _           ____                ______                     __          __        _
 | |         |  _ \              | |____|                    \ \        / /       | |
 | |   | | | |  _ < / _` | '_ \  |  __| '__| '_ ` _ \ / _ \ \/  \/ / _ \| '__| |/ /
 | |___| |_| | |_) | (_| | | | |_|  | | | (_| | | | | | |  __/\  /\  / (_) | |  |   <
 |______\__,_|____/ \__,_|_| |_(_)_|  |_|  \__,_|_| |_| |_|\___| \/  \/ \___/|_|  |_|\_\
*Copyright @ yswenli All Rights Reserved.
*CLR版本： .net10.0
*命名空间：LuBan.AIAgent.Hosting
*文件名： AttachmentReplayChatClient
*描述：同回合内附件内容降级装饰器：首轮请求全量携带，首轮响应完成后同轮后续请求剥离为引用占位
*
*****************************************************************************/

namespace LuBan.AIAgent.Hosting;

/// <summary>
/// 同回合内附件内容降级装饰器。
/// </summary>
/// <remarks>
/// 一轮用户回合内可能多次请求 LLM（工具调用循环）。首轮请求原样携带附件全量（图片字节 + 内联文本围栏）；
/// 首轮响应完整返回后，同轮后续的内层请求把当前回合 user 消息的附件媒体与围栏正文替换为引用占位，
/// 避免每轮往返重复把附件内容塞进输入上下文。回合边界由 <see cref="TurnMetrics.TurnVersion"/> 判定，
/// 新回合复位、首轮重新全量。未注册 <see cref="TurnMetrics"/> 时不做剥离（避免跨回合误降级）。
/// </remarks>
internal sealed class AttachmentReplayChatClient : DelegatingChatClient
{
    private readonly TurnMetrics? _metrics;
    private readonly object _gate = new();
    private long _turnVersion;
    private bool _firstRoundDone;

    private static readonly Regex FenceBlockRegex = new(
        @"--- 附件 [^\n]* ---\r?\n.*?\r?\n--- 附件结束 ---",
        RegexOptions.Singleline | RegexOptions.Compiled);

    private static readonly Regex BlankLineRegex = new(
        @"\r?\n[ \t]*(\r?\n){2,}",
        RegexOptions.Compiled);

    /// <summary>创建装饰器。</summary>
    /// <param name="inner">被包装的聊天客户端。</param>
    /// <param name="metrics">回合级用量采集器；为 null 时不做剥离。</param>
    public AttachmentReplayChatClient(IChatClient inner, TurnMetrics? metrics)
        : base(inner)
    {
        _metrics = metrics;
        _turnVersion = metrics?.TurnVersion ?? 0;
    }

    /// <inheritdoc />
    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var outgoing = IsFirstRoundDone() ? RewriteMessages(messages) : messages;
        var response = await base.GetResponseAsync(outgoing, options, cancellationToken).ConfigureAwait(false);
        MarkFirstRoundDone();
        return response!;
    }

    /// <inheritdoc />
    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var outgoing = IsFirstRoundDone() ? RewriteMessages(messages) : messages;
        await foreach (var update in base
                           .GetStreamingResponseAsync(outgoing, options, cancellationToken)
                           .ConfigureAwait(false))
        {
            yield return update;
        }

        MarkFirstRoundDone();
    }

    /// <summary>判定当前回合是否已完成首轮；跨回合时复位状态。无边界信号时返回 false（透传）。</summary>
    private bool IsFirstRoundDone()
    {
        if (_metrics is null) return false;

        lock (_gate)
        {
            if (_metrics.TurnVersion != _turnVersion)
            {
                _turnVersion = _metrics.TurnVersion;
                _firstRoundDone = false;
            }

            return _firstRoundDone;
        }
    }

    private void MarkFirstRoundDone()
    {
        lock (_gate)
        {
            _firstRoundDone = true;
        }
    }

    /// <summary>重写携带附件引用的当前回合 user 消息；无引用清单时原样返回。</summary>
    private static IList<ChatMessage> RewriteMessages(IEnumerable<ChatMessage> messages)
    {
        var list = messages as IList<ChatMessage> ?? messages.ToList();
        var index = FindAttachmentUserIndex(list);
        if (index < 0) return list;

        var rewritten = new List<ChatMessage>(list);
        rewritten[index] = RewriteMessage(list[index]);
        return rewritten;
    }

    private static int FindAttachmentUserIndex(IList<ChatMessage> messages)
    {
        for (var i = messages.Count - 1; i >= 0; i--)
        {
            var msg = messages[i];
            if (msg.Role != ChatRole.User) continue;
            if (TryGetRefs(msg, out _)) return i;
        }

        return -1;
    }

    private static bool TryGetRefs(ChatMessage message, out IReadOnlyList<Attachments.AttachmentRef> refs)
    {
        refs = Array.Empty<Attachments.AttachmentRef>();
        if (message.AdditionalProperties is not { Count: > 0 } properties) return false;

        foreach (var kvp in properties)
        {
            if (kvp.Key != Attachments.AttachmentMessageBuilder.AttachmentRefsKey) continue;
            if (kvp.Value is IReadOnlyList<Attachments.AttachmentRef> list && list.Count > 0)
            {
                refs = list;
                return true;
            }
        }

        return false;
    }

    private static ChatMessage RewriteMessage(ChatMessage message)
    {
        TryGetRefs(message, out var refs);

        var retained = new List<AIContent>();
        foreach (var content in message.Contents)
        {
            switch (content)
            {
                case DataContent:
                case UriContent:
                    // 剥离媒体字节：首轮已提供，后续请求不重复发送图片/内联文件字节。
                    break;
                case TextContent text:
                    var stripped = StripFences(text.Text);
                    if (!string.IsNullOrWhiteSpace(stripped))
                    {
                        retained.Add(new TextContent(stripped));
                    }
                    break;
                default:
                    retained.Add(content);
                    break;
            }
        }

        retained.Add(new TextContent(BuildPlaceholder(refs)));

        return new ChatMessage(ChatRole.User, retained)
        {
            AdditionalProperties = message.AdditionalProperties,
            MessageId = message.MessageId
        };
    }

    /// <summary>去掉文本中的附件围栏块，保留用户正文；压缩相邻空行。</summary>
    private static string StripFences(string? text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        var without = FenceBlockRegex.Replace(text, string.Empty);
        return BlankLineRegex.Replace(without, Environment.NewLine + Environment.NewLine).Trim();
    }

    private static string BuildPlaceholder(IReadOnlyList<Attachments.AttachmentRef> refs)
    {
        var parts = refs.Select(r => string.IsNullOrEmpty(r.SourcePath)
            ? r.FileName
            : $"{r.FileName}（{r.SourcePath}）");

        return $"[附件已在首轮提供: {string.Join("；", parts)}；后续请求不再重复附件内容，如需查看请用 Read 工具读取对应文件。]";
    }
}
