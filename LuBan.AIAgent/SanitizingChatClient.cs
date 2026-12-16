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
*命名空间：LuBan.AIAgent
*文件名： SanitizingChatClient
*版本号： V1.0.0.0
*唯一标识：e2811310-57da-479d-bb83-7b7ec92040a3
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/7/31
*描述：聊天消息清洗与循环防护客户端
*
*=================================================
*修改标记
*修改时间：2026/7/31
*修改人： yswenli
*版本号： V1.0.0.0
*描述：聊天消息清洗与循环防护客户端
*
*****************************************************************************/
namespace LuBan.AIAgent;

/// <summary>
/// 聊天消息清洗与循环防护客户端
/// </summary>
public class SanitizingChatClient : IChatClient
{
    private readonly IChatClient _inner;
    private readonly LoopGuardOptions _loopGuard;

    /// <summary>
    /// 包装底层聊天客户端，对传入消息做清洗，并在检测到重复工具调用时注入防护提示。
    /// </summary>
    /// <param name="inner">真正执行请求的底层聊天客户端。</param>
    /// <param name="loopGuard">循环防护配置；null 时使用默认配置（开启，重复阈值 3）。</param>
    public SanitizingChatClient(IChatClient inner, LoopGuardOptions? loopGuard = null)
    {
        _inner = inner;
        _loopGuard = loopGuard ?? new LoopGuardOptions();
    }

    /// <summary>
    /// 获取聊天响应（同步）
    /// </summary>
    public async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var source = messages as IList<ChatMessage> ?? messages.ToList();
            var sanitized = SanitizeMessages(source);
            InjectLoopGuardIfNeeded(sanitized, source);
            return await _inner.GetResponseAsync(sanitized, options, cancellationToken);
        }
        catch (Exception ex)
        {
            Logger.Error("SanitizingChatClient.GetResponseAsync 失败", ex, options?.ModelId ?? "unknown");
            throw;
        }
    }

    /// <summary>
    /// 获取聊天响应（流式）
    /// </summary>
    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        return StreamCoreAsync(messages, options, cancellationToken);
    }

    private async IAsyncEnumerable<ChatResponseUpdate> StreamCoreAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        List<ChatMessage> sanitized;
        try
        {
            var source = messages as IList<ChatMessage> ?? messages.ToList();
            sanitized = SanitizeMessages(source);
            InjectLoopGuardIfNeeded(sanitized, source);
        }
        catch (Exception ex)
        {
            Logger.Error("SanitizingChatClient.StreamCoreAsync 消息清洗失败", ex, options?.ModelId ?? "unknown");
            throw;
        }

        IAsyncEnumerator<ChatResponseUpdate>? enumerator = null;
        try
        {
            enumerator = _inner.GetStreamingResponseAsync(sanitized, options, cancellationToken).GetAsyncEnumerator(cancellationToken);
            while (true)
            {
                try
                {
                    if (!await enumerator.MoveNextAsync())
                        break;
                }
                catch (ArgumentOutOfRangeException) when (!cancellationToken.IsCancellationRequested)
                {
                    continue;
                }
                yield return enumerator.Current;
            }
        }
        finally
        {
            if (enumerator is not null)
                await enumerator.DisposeAsync();
        }
    }

    /// <summary>
    /// 按类型与可选键从底层客户端取得扩展服务。
    /// </summary>
    /// <param name="serviceType">期望获取的服务类型。</param>
    /// <param name="key">同一类型下用于区分实例的可选键。</param>
    /// <returns>底层客户端提供的服务实例；不支持时返回 null。</returns>
    public object? GetService(Type serviceType, object? key = null)
        => _inner.GetService(serviceType, key);

    /// <summary>
    /// 释放资源
    /// </summary>
    public void Dispose()
    {
        _inner.Dispose();
        GC.SuppressFinalize(this);
    }

    private static List<ChatMessage> SanitizeMessages(IEnumerable<ChatMessage> messages)
    {
        var result = new List<ChatMessage>();

        foreach (var msg in messages)
        {
            if (msg.Contents == null || msg.Contents.Count == 0)
                continue;

            var hasToolCalls = msg.Contents.OfType<FunctionCallContent>().Any();
            var hasToolResults = msg.Contents.OfType<FunctionResultContent>().Any();

            if (msg.Role == ChatRole.Assistant && hasToolCalls)
            {
                var textParts = msg.Contents
                    .OfType<TextContent>()
                    .Where(t => !string.IsNullOrEmpty(t.Text))
                    .ToList();

                var toolCalls = msg.Contents.OfType<FunctionCallContent>().ToList();

                var newContents = new List<AIContent>();
                newContents.AddRange(textParts.Cast<AIContent>());
                newContents.AddRange(toolCalls.Cast<AIContent>());

                result.Add(new ChatMessage(msg.Role, newContents)
                {
                    AdditionalProperties = msg.AdditionalProperties,
                    MessageId = msg.MessageId
                });
            }
            else if (msg.Role == ChatRole.Tool && hasToolResults)
            {
                var newContents = new List<AIContent>();
                foreach (var r in msg.Contents.OfType<FunctionResultContent>())
                {
                    if (IsEmptyResult(r))
                    {
                        newContents.Add(new FunctionResultContent(r.CallId, "(工具返回空结果)"));
                    }
                    else
                    {
                        newContents.Add(r);
                    }
                }

                result.Add(new ChatMessage(msg.Role, newContents)
                {
                    AdditionalProperties = msg.AdditionalProperties,
                    MessageId = msg.MessageId
                });
            }
            else
            {
                var validParts = msg.Contents
                    .Where(c => !IsEmptyContent(c))
                    .ToList();

                // 显式契约：user 消息中的图片/文件内容（DataContent/UriContent 等）不得在此丢弃。
                // IsEmptyContent 仅对空 TextContent 返回 true，故非文本内容天然保留；此断言防止未来重构误删。
                if (msg.Role == ChatRole.User)
                {
                    var droppedNonText = msg.Contents
                        .Where(c => c is not TextContent)
                        .Any(c => !validParts.Contains(c));
                    if (droppedNonText)
                        throw new InvalidOperationException("SanitizingChatClient 丢弃了非文本内容，违反多模态附件契约");
                }

                if (validParts.Count == 0)
                    continue;

                if (msg.Role == ChatRole.Assistant)
                {
                    var hasText = validParts.OfType<TextContent>().Any();
                    if (!hasText)
                        continue;
                }

                result.Add(new ChatMessage(msg.Role, validParts)
                {
                    AdditionalProperties = msg.AdditionalProperties,
                    MessageId = msg.MessageId
                });
            }
        }

        return result;
    }

    private static bool IsEmptyContent(AIContent content)
    {
        if (content is TextContent text)
            return string.IsNullOrWhiteSpace(text.Text);
        return false;
    }

    private static bool IsEmptyResult(FunctionResultContent result)
    {
        if (result.Result == null) return true;
        if (result.Result is string s) return string.IsNullOrWhiteSpace(s);
        if (result.Result is ToolResult tr) return !tr.IsSuccess || tr.Message == null;
        return false;
    }

    /// <summary>
    /// 检测本轮尾部连续重复的相同工具调用（工具名 + 参数一致），达到阈值时注入系统提醒。
    /// 只在模型明显原地打转时提醒改变思路，不因「连续多轮工具调用」而要求模型停止——
    /// 正常的长流程任务可以持续多轮调用不同工具，总轮次硬上限由 FunctionInvokingChatClient 的
    /// MaximumIterationsPerRequest（MaxToolLoopIterations）兜底。
    /// </summary>
    private void InjectLoopGuardIfNeeded(List<ChatMessage> messages, IList<ChatMessage> sourceMessages)
    {
        if (!_loopGuard.Enabled)
            return;

        var threshold = Math.Max(2, _loopGuard.MaxRepeatedCalls);
        // 判定基于清洗前的原始消息：清洗会把失败/空结果替换成占位文本，丢失失败状态
        var tail = CollectTurnTailCalls(sourceMessages);

        // 1) 同一调用（工具名 + 参数）连续重复：典型原地打转
        var repeated = CountRepeatedIdentical(tail, out var repeatedToolName);
        if (repeated >= threshold)
        {
            messages.Add(new ChatMessage(ChatRole.System,
                $"检测到你已连续 {repeated} 次以相同参数调用工具「{repeatedToolName}」，重复调用不会产生新的结果。" +
                "请立即调整：更换参数或改用其它工具，或者基于已有结果直接回答、总结当前进展。\n" +
                "若确实需要轮询等待外部状态变化，请先向用户说明轮询进度与已观察到的变化，不要无说明地重复相同调用。"));
            return;
        }

        // 2) 同一工具连续失败：继续原样重试没有意义
        var failed = CountConsecutiveSameToolFailure(tail, out var failedToolName, out var lastError);
        if (failed >= threshold)
        {
            var errorHint = string.IsNullOrWhiteSpace(lastError) ? "" : $"（最近一次错误：{Truncate(lastError!, 200)}）";
            messages.Add(new ChatMessage(ChatRole.System,
                $"检测到工具「{failedToolName}」已连续 {failed} 次调用失败{errorHint}。" +
                "请不要继续原样重试：先分析失败原因、修正参数或改用其它方式；" +
                "若确实无法完成，请向用户说明当前阻塞点。"));
        }
    }

    /// <summary>本轮尾部的一次工具调用（按时间正序）：签名、工具名与是否失败。</summary>
    private readonly record struct TailToolCall(string Name, string Signature, bool Failed, string? Error);

    /// <summary>
    /// 收集本轮（当前用户消息之后）尾部连续 assistant 工具调用及其结果，按时间正序返回。
    /// 遇到非 assistant/tool 消息或无工具调用的 assistant 消息即停止。
    /// </summary>
    private static List<TailToolCall> CollectTurnTailCalls(IList<ChatMessage> messages)
    {
        var tail = new List<TailToolCall>();
        // 工具结果在消息序列中位于对应 assistant 调用之后；反向扫描时先收集 callId 与失败状态
        var results = new Dictionary<string, (bool Failed, string? Error)>(StringComparer.Ordinal);

        for (var i = messages.Count - 1; i >= 0; i--)
        {
            var msg = messages[i];
            if (msg.Role == ChatRole.Tool)
            {
                foreach (var result in msg.Contents?.OfType<FunctionResultContent>() ?? Enumerable.Empty<FunctionResultContent>())
                {
                    var callId = result.CallId;
                    if (string.IsNullOrEmpty(callId) || results.ContainsKey(callId))
                        continue;

                    // 用户取消/停止与 Plan 模式未执行不属于业务失败，不计入「连续失败」判定
                    string? error = null;
                    var isFailure = !ToolResult.IsUserCancelled(result.Result)
                        && !ToolResult.IsStopped(result.Result)
                        && !ToolResult.IsPlanned(result.Result)
                        && ToolResult.IsFailure(result.Result, out error);
                    results[callId] = (isFailure, error);
                }

                continue;
            }

            if (msg.Role != ChatRole.Assistant)
                break;

            var calls = msg.Contents?.OfType<FunctionCallContent>().ToList();
            if (calls is not { Count: > 0 })
                break;

            for (var c = calls.Count - 1; c >= 0; c--)
            {
                var call = calls[c];
                var failed = false;
                string? error = null;
                if (!string.IsNullOrEmpty(call.CallId) && results.TryGetValue(call.CallId, out var outcome))
                {
                    failed = outcome.Failed;
                    error = outcome.Error;
                }

                tail.Add(new TailToolCall(call.Name ?? "", BuildCallSignature(call), failed, error));
            }
        }

        tail.Reverse();
        return tail;
    }

    /// <summary>统计尾部连续相同调用签名（工具名 + 参数一致）的次数。</summary>
    private static int CountRepeatedIdentical(List<TailToolCall> tail, out string? toolName)
    {
        toolName = null;
        var repeat = 0;
        for (var i = tail.Count - 1; i >= 0; i--)
        {
            if (repeat == 0)
            {
                toolName = tail[i].Name;
                repeat = 1;
            }
            else if (string.Equals(tail[i].Signature, tail[i + 1].Signature, StringComparison.Ordinal))
            {
                repeat++;
            }
            else
            {
                break;
            }
        }

        return repeat;
    }

    /// <summary>统计尾部同一工具连续失败（不要求参数相同）的次数。</summary>
    private static int CountConsecutiveSameToolFailure(List<TailToolCall> tail, out string? toolName, out string? lastError)
    {
        toolName = null;
        lastError = null;
        var count = 0;
        for (var i = tail.Count - 1; i >= 0; i--)
        {
            if (!tail[i].Failed)
                break;

            if (count == 0)
            {
                toolName = tail[i].Name;
                lastError = tail[i].Error;
                count = 1;
            }
            else if (string.Equals(tail[i].Name, toolName, StringComparison.Ordinal))
            {
                count++;
            }
            else
            {
                break;
            }
        }

        return count;
    }

    private static string Truncate(string text, int max)
        => text.Length <= max ? text : text[..max] + "…";

    /// <summary>构造工具调用签名：工具名 + 按参数名排序的序列化参数。</summary>
    private static string BuildCallSignature(FunctionCallContent call)
    {
        var sb = new StringBuilder(call.Name ?? "");
        if (call.Arguments is { Count: > 0 })
        {
            foreach (var pair in call.Arguments.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                sb.Append('|').Append(pair.Key).Append('=');
                try
                {
                    sb.Append(JsonSerializer.Serialize(pair.Value));
                }
                catch
                {
                    sb.Append(pair.Value?.ToString());
                }
            }
        }

        return sb.ToString();
    }
}
