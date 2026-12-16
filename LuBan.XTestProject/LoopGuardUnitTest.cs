/****************************************************************************
*Copyright @ yswenli All Rights Reserved.
*CLR版本： .net10.0
*命名空间：LuBan.XTestProject
*文件名： LoopGuardUnitTest
*描述：验证循环防护只在重复调用/连续失败时提醒，不再按纯工具调用轮数要求模型停止
*
*****************************************************************************/
using LuBan.AIAgent;
using LuBan.AIAgent.Abstractions;
using LuBan.AIAgent.Configuration;
using Microsoft.Extensions.AI;

namespace LuBan.XTestProject;

[TestClass]
public class LoopGuardUnitTest
{
    private sealed class CapturingChatClient : IChatClient
    {
        public List<ChatMessage> LastMessages { get; private set; } = new();

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            LastMessages = messages.ToList();
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, "ok")));
        }

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            LastMessages = messages.ToList();
            yield return new ChatResponseUpdate(ChatRole.Assistant, "ok");
            await Task.CompletedTask;
        }

        public object? GetService(Type serviceType, object? key = null) => null;

        public void Dispose() { }
    }

    private static List<ChatMessage> BuildToolRounds(
        int rounds, bool sameCall, bool failResult = false,
        Func<int, ToolResult>? resultFactory = null)
    {
        var messages = new List<ChatMessage> { new(ChatRole.User, "完成长任务") };
        for (var i = 0; i < rounds; i++)
        {
            var args = sameCall
                ? new Dictionary<string, object?> { ["path"] = "README.md" }
                : new Dictionary<string, object?> { ["path"] = $"file-{i}.cs" };
            var call = new FunctionCallContent($"call-{i}", "ReadFileAsync", args);
            messages.Add(new ChatMessage(ChatRole.Assistant, new List<AIContent> { call }));

            ToolResult result = resultFactory?.Invoke(i)
                ?? (failResult ? ToolResult.Fail<string>("文件不存在") : ToolResult.Ok("ok"));
            messages.Add(new ChatMessage(ChatRole.Tool, new List<AIContent>
            {
                new FunctionResultContent($"call-{i}", result)
            }));
        }

        return messages;
    }

    [TestMethod]
    public async Task 连续多轮不同工具调用不注入停止提示()
    {
        var client = new CapturingChatClient();
        var guard = new SanitizingChatClient(client, new LoopGuardOptions());

        await guard.GetResponseAsync(BuildToolRounds(10, sameCall: false));

        Assert.AreEqual(21, client.LastMessages.Count, "正常的多轮工具调用不应被插入任何防护提示");
        Assert.IsFalse(client.LastMessages.Any(m => m.Role == ChatRole.System));
    }

    [TestMethod]
    public async Task 相同参数连续重复调用达到阈值时注入调整提醒()
    {
        var client = new CapturingChatClient();
        var guard = new SanitizingChatClient(client, new LoopGuardOptions { MaxRepeatedCalls = 3 });

        await guard.GetResponseAsync(BuildToolRounds(3, sameCall: true));

        var guardMessage = client.LastMessages.LastOrDefault();
        Assert.IsNotNull(guardMessage);
        Assert.AreEqual(ChatRole.System, guardMessage.Role);
        StringAssert.Contains(guardMessage.Text, "ReadFileAsync");
        StringAssert.Contains(guardMessage.Text, "相同参数");
        StringAssert.Contains(guardMessage.Text, "调整");
        Assert.IsFalse(guardMessage.Text!.Contains("立即停止调用工具"), "不应再一刀切要求模型停止工具调用");
    }

    [TestMethod]
    public async Task 重复次数低于阈值不注入提醒()
    {
        var client = new CapturingChatClient();
        var guard = new SanitizingChatClient(client, new LoopGuardOptions { MaxRepeatedCalls = 3 });

        await guard.GetResponseAsync(BuildToolRounds(2, sameCall: true));

        Assert.AreEqual(5, client.LastMessages.Count);
        Assert.IsFalse(client.LastMessages.Any(m => m.Role == ChatRole.System));
    }

    [TestMethod]
    public async Task 同一工具连续失败达到阈值时注入分析提醒()
    {
        var client = new CapturingChatClient();
        var guard = new SanitizingChatClient(client, new LoopGuardOptions { MaxRepeatedCalls = 3 });

        await guard.GetResponseAsync(BuildToolRounds(3, sameCall: false, failResult: true));

        var guardMessage = client.LastMessages.LastOrDefault();
        Assert.IsNotNull(guardMessage);
        Assert.AreEqual(ChatRole.System, guardMessage.Role);
        StringAssert.Contains(guardMessage.Text, "连续 3 次调用失败");
        StringAssert.Contains(guardMessage.Text, "文件不存在");
    }

    [TestMethod]
    public async Task 用户取消或计划中结果不计为连续失败()
    {
        var client = new CapturingChatClient();
        var guard = new SanitizingChatClient(client, new LoopGuardOptions { MaxRepeatedCalls = 3 });

        // 参数各不相同：只触发「同一工具连续失败」判定路径
        await guard.GetResponseAsync(BuildToolRounds(3, sameCall: false,
            resultFactory: i => i switch
            {
                0 => ToolResult.Cancelled<string>(),
                1 => ToolResult.Plan<string>(),
                _ => ToolResult.Stop<string>()
            }));

        Assert.AreEqual(7, client.LastMessages.Count);
        Assert.IsFalse(client.LastMessages.Any(m => m.Role == ChatRole.System),
            "用户取消/停止与 Plan 未执行不是业务失败，不应注入连续失败提醒");
    }

    [TestMethod]
    public async Task 关闭循环防护时不注入提醒()
    {
        var client = new CapturingChatClient();
        var guard = new SanitizingChatClient(client, new LoopGuardOptions { Enabled = false });

        await guard.GetResponseAsync(BuildToolRounds(5, sameCall: true));

        Assert.AreEqual(11, client.LastMessages.Count);
        Assert.IsFalse(client.LastMessages.Any(m => m.Role == ChatRole.System));
    }
}
