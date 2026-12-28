/****************************************************************************
*Copyright @ yswenli All Rights Reserved.
*CLR版本： .net10.0
*命名空间：LuBan.XTestProject
*文件名： SubAgentUsageChatClientUnitTest
*描述：验证子智能体用量装饰器：捕获 UsageContent、回传回合采集器、异常时也保留已产生用量
*****************************************************************************/
using LuBan.AIAgent.Hosting;
using LuBan.AIAgent.Tools.SubAgent;
using Microsoft.Extensions.AI;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace LuBan.XTestProject;

[TestClass]
public class SubAgentUsageChatClientUnitTest
{
    [TestMethod]
    public async System.Threading.Tasks.Task Streaming_UsageContent_IsMergedIntoParentTurnMetrics()
    {
        var metrics = new TurnMetrics();
        metrics.BeginTurn();
        metrics.RecordUsage(new UsageDetails { InputTokenCount = 100, OutputTokenCount = 20 });

        var inner = new ScriptedChatClient(
            new List<AIContent>[]
            {
                new List<AIContent>
                {
                    new UsageContent(new UsageDetails
                    {
                        InputTokenCount = 400,
                        OutputTokenCount = 40,
                        CachedInputTokenCount = 300,
                        ReasoningTokenCount = 5,
                        TotalTokenCount = 440
                    })
                },
                new List<AIContent>
                {
                    new UsageContent(new UsageDetails
                    {
                        InputTokenCount = 500,
                        OutputTokenCount = 50,
                        TotalTokenCount = 550
                    })
                }
            });
        var client = new SubAgentUsageChatClient(inner, metrics, "call-1", "写实施计划");

        await foreach (var _ in client.GetStreamingResponseAsync(new[] { new ChatMessage(ChatRole.User, "任务") }))
        {
        }
        await foreach (var _ in client.GetStreamingResponseAsync(new[] { new ChatMessage(ChatRole.User, "继续") }))
        {
        }

        // 子智能体两次模型调用的用量并入本轮合计，但不改写主智能体的最近输入与上下文
        Assert.AreEqual(1000L, metrics.InputTokens);
        Assert.AreEqual(300L, metrics.CachedInputTokens);
        Assert.AreEqual(5L, metrics.ReasoningTokens);
        Assert.AreEqual(110L, metrics.OutputTokens);
        Assert.AreEqual(1110L, metrics.TotalTokens);
        Assert.AreEqual(3, metrics.RequestCount);
        Assert.AreEqual(100L, metrics.LastInputTokens);

        Assert.AreEqual(1, metrics.SubAgentUsages.Count);
        var detail = metrics.SubAgentUsages[0];
        Assert.AreEqual("call-1", detail.CallId);
        Assert.AreEqual("写实施计划", detail.Name);
        Assert.AreEqual(900, detail.InputTokens);
        Assert.AreEqual(90, detail.OutputTokens);
        Assert.AreEqual(990, detail.TotalTokens);
        Assert.AreEqual(2, detail.RequestCount);
    }

    [TestMethod]
    public async System.Threading.Tasks.Task Streaming_ErrorMidway_StillReportsPartialUsage()
    {
        var metrics = new TurnMetrics();
        metrics.BeginTurn();
        var inner = new ScriptedChatClient(
            new List<AIContent>[]
            {
                new List<AIContent>
                {
                    new UsageContent(new UsageDetails { InputTokenCount = 200, OutputTokenCount = 10, TotalTokenCount = 210 })
                }
            },
            throwAfterFirst: true);
        var client = new SubAgentUsageChatClient(inner, metrics, "call-2", "中途失败的任务");

        var failed = false;
        try
        {
            await foreach (var _ in client.GetStreamingResponseAsync(new[] { new ChatMessage(ChatRole.User, "任务") }))
            {
            }
        }
        catch (InvalidOperationException)
        {
            failed = true;
        }

        Assert.IsTrue(failed);
        Assert.AreEqual(210L, metrics.TotalTokens);
        Assert.AreEqual(1, metrics.SubAgentUsages.Count);
        Assert.AreEqual("call-2", metrics.SubAgentUsages[0].CallId);
    }

    /// <summary>按脚本依次产出用量内容；可选在首个更新后抛异常。</summary>
    private sealed class ScriptedChatClient(IReadOnlyList<AIContent>[] scripts, bool throwAfterFirst = false) : IChatClient
    {
        private int _index;

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
            => Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, "stub")));

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.CompletedTask;
            var script = scripts[Math.Min(_index, scripts.Length - 1)];
            _index++;
            yield return new ChatResponseUpdate(ChatRole.Assistant, script.ToList());
            if (throwAfterFirst)
            {
                throw new InvalidOperationException("模拟上游失败");
            }
            yield return new ChatResponseUpdate(ChatRole.Assistant, "完成");
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose() { }
    }
}
