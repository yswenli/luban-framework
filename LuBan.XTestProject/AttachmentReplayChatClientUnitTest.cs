/****************************************************************************
  _           ____                ______                     __          __        _
 | |         |  _ \              | |____|                    \ \        / /       | |
 | |   | | | |  _ < / _` | '_ \  |  __| '__| '_ ` _ \ / _ \ \/  \/ / _ \| '__| |/ /
 | |___| |_| | |_) | (_| | | | |_|  | | | (_| | | | | | |  __/\  /\  / (_) | |  |   <
 |______\__,_|____/ \__,_|_| |_(_)_|  |_|  \__,_|_| |_| |_|\___| \/  \/ \___/|_|  |_|\_\
*Copyright @ yswenli All Rights Reserved.
*CLR版本： .net10.0
*命名空间：LuBan.XTestProject
*文件名： AttachmentReplayChatClientUnitTest
*描述：同轮附件降级装饰器：首轮全量、二次请求剥离媒体与围栏为引用占位、回合复位、无引用透传
*
*****************************************************************************/

using LuBan.AIAgent.Attachments;
using LuBan.AIAgent.Hosting;
using Microsoft.Extensions.AI;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace LuBan.XTestProject;

[TestClass]
public class AttachmentReplayChatClientUnitTest
{
    [TestMethod]
    public async Task Streaming_FirstRoundKeepsFullContent_SecondRoundStripsToPlaceholder()
    {
        var metrics = new TurnMetrics();
        metrics.BeginTurn();
        var inner = new RecordingChatClient();
        var client = new AttachmentReplayChatClient(inner, metrics);

        var message = BuildAttachmentMessage();

        // 首轮：全量透传
        await foreach (var _ in client.GetStreamingResponseAsync(new[] { message })) { }
        Assert.AreEqual(1, inner.Calls.Count);
        var first = inner.Calls[0][0];
        Assert.IsTrue(first.Contents.OfType<DataContent>().Any());
        var firstText = first.Contents.OfType<TextContent>().Single().Text;
        Assert.IsTrue(firstText!.Contains("--- 附件 a.cs ---"));
        Assert.IsTrue(firstText.Contains("var x=1;"));

        // 第二轮迭代：剥离媒体与围栏，保留正文与占位（文件名 + 路径）
        await foreach (var _ in client.GetStreamingResponseAsync(new[] { message })) { }
        Assert.AreEqual(2, inner.Calls.Count);
        var second = inner.Calls[1][0];
        Assert.IsFalse(second.Contents.OfType<DataContent>().Any());
        Assert.IsFalse(second.Contents.OfType<UriContent>().Any());

        var texts = second.Contents.OfType<TextContent>().Select(t => t.Text).ToList();
        Assert.IsTrue(texts.Contains("看看这两个"));
        var placeholder = texts.Single(t => t!.StartsWith("[附件已在首轮提供:"));
        Assert.IsTrue(placeholder!.Contains("a.cs（/tmp/a.cs）"));
        Assert.IsTrue(placeholder.Contains("b.png（/tmp/b.png）"));
        Assert.IsFalse(placeholder.Contains("var x=1;"));
        Assert.IsFalse(texts.Any(t => t!.Contains("--- 附件")));
    }

    [TestMethod]
    public async Task Streaming_NewTurnResets_GoesFullAgain()
    {
        var metrics = new TurnMetrics();
        metrics.BeginTurn();
        var inner = new RecordingChatClient();
        var client = new AttachmentReplayChatClient(inner, metrics);
        var message = BuildAttachmentMessage();

        await foreach (var _ in client.GetStreamingResponseAsync(new[] { message })) { }
        await foreach (var _ in client.GetStreamingResponseAsync(new[] { message })) { }
        Assert.IsFalse(inner.Calls[1][0].Contents.OfType<DataContent>().Any());

        // 新回合：复位，首轮重新全量
        metrics.BeginTurn();
        await foreach (var _ in client.GetStreamingResponseAsync(new[] { message })) { }
        Assert.IsTrue(inner.Calls[2][0].Contents.OfType<DataContent>().Any());
    }

    [TestMethod]
    public async Task GetResponseAsync_SecondCall_StripsToPlaceholder()
    {
        var metrics = new TurnMetrics();
        metrics.BeginTurn();
        var inner = new RecordingChatClient();
        var client = new AttachmentReplayChatClient(inner, metrics);
        var message = BuildAttachmentMessage();

        await client.GetResponseAsync(new[] { message });
        await client.GetResponseAsync(new[] { message });

        var second = inner.Calls[1][0];
        Assert.IsFalse(second.Contents.OfType<DataContent>().Any());
        var texts = second.Contents.OfType<TextContent>().Select(t => t.Text).ToList();
        Assert.IsTrue(texts.Any(t => t!.StartsWith("[附件已在首轮提供:")));
        Assert.IsTrue(texts.Contains("看看这两个"));
    }

    [TestMethod]
    public async Task Streaming_HistoryMessageWithoutRefs_IsUntouched()
    {
        var metrics = new TurnMetrics();
        metrics.BeginTurn();
        var inner = new RecordingChatClient();
        var client = new AttachmentReplayChatClient(inner, metrics);

        var historyUser = new ChatMessage(ChatRole.User, "上一轮的问题");
        var current = BuildAttachmentMessage();
        var assistant = new ChatMessage(ChatRole.Assistant, "思考中");

        await foreach (var _ in client.GetStreamingResponseAsync(new[] { historyUser, current, assistant })) { }
        await foreach (var _ in client.GetStreamingResponseAsync(new[] { historyUser, current, assistant })) { }

        var second = inner.Calls[1];
        Assert.AreEqual(historyUser.Text, second[0].Contents.OfType<TextContent>().Single().Text);
        Assert.AreEqual(3, second.Count);
    }

    [TestMethod]
    public async Task Streaming_MetricsNull_PassthroughWithoutStripping()
    {
        var inner = new RecordingChatClient();
        var client = new AttachmentReplayChatClient(inner, null);
        var message = BuildAttachmentMessage();

        await foreach (var _ in client.GetStreamingResponseAsync(new[] { message })) { }
        await foreach (var _ in client.GetStreamingResponseAsync(new[] { message })) { }

        Assert.IsTrue(inner.Calls[1][0].Contents.OfType<DataContent>().Any());
    }

    private static ChatMessage BuildAttachmentMessage()
    {
        var text = new ProcessedAttachment
        {
            Info = new AttachmentInfo("a.cs", "text/plain", 8, AttachmentKind.TextFile, "/tmp/a.cs"),
            Content = new TextContent("var x=1;")
        };
        var img = new ProcessedAttachment
        {
            Info = new AttachmentInfo("b.png", "image/png", 3, AttachmentKind.Image, "/tmp/b.png"),
            Content = new DataContent(new byte[] { 1, 2, 3 }, "image/png")
        };
        return AttachmentMessageBuilder.Build("看看这两个", new[] { text, img });
    }

    private sealed class RecordingChatClient : IChatClient
    {
        public List<IList<ChatMessage>> Calls { get; } = new();

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            Calls.Add(messages.ToList());
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, "ok")));
        }

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            Calls.Add(messages.ToList());
            yield return new ChatResponseUpdate(ChatRole.Assistant, "ok");
            await Task.CompletedTask;
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose() { }
    }
}
