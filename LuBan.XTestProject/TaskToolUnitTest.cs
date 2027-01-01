/****************************************************************************
  _           ____                ______                     __          __        _
 | |         |  _ \              |  ____|                    \ \        / /       | |
 | |    _   _| |_) | __ _ _ __   | |__ _ __ __ _ _ __ ___   __\ \  /\  / /__  _ __| | __
 | |   | | | |  _ < / _` | '_ \  |  __| '__/ _` | '_ ` _ \ / _ \ \/  \/ / _ \| '__| |/ /
 | |___| |_| | |_) | (_| | | | |_| |    | | | (_| | | | | | |  __/\  /\  / (_) | |  |   <
 |______\__,_|____/ \__,_|_| |_(_)_|  |_|  \__,_|_| |_| |_|\___| \/  \/ \___/|_|  |_|\_\
*Copyright @ yswenli All Rights Reserved.
*CLR版本： .net10.0
*命名空间：LuBan.XTestProject
*文件名： TaskToolUnitTest
*描述：验证任务子智能体（TaskSubAgent）工具的子智能体工具组解析、结果截断与参数校验
*
*****************************************************************************/
using LuBan.AIAgent.Abstractions;
using LuBan.AIAgent.Configuration;
using LuBan.AIAgent.Tools.SubAgent;
using Microsoft.Extensions.AI;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace LuBan.XTestProject;

[TestClass]
public class TaskToolUnitTest
{
    [TestMethod]
    public void 工具名与描述_中英文均可识别()
    {
        Assert.AreEqual("TaskSubAgent", TaskToolGroup.ToolName);
        Assert.AreEqual("task", TaskToolGroup.GroupName);
        var description = typeof(TaskToolGroup).GetMethod(nameof(TaskToolGroup.DispatchAsync))!
            .GetCustomAttributes(typeof(System.ComponentModel.DescriptionAttribute), false)
            .Cast<System.ComponentModel.DescriptionAttribute>()
            .First().Description;
        StringAssert.Contains(description, "任务子智能体");
        StringAssert.Contains(description, "task sub-agent");
        Assert.AreEqual("任务子智能体", ToolDisplayNames.GetAction(TaskToolGroup.ToolName));
        Assert.AreEqual("🤖", ToolDisplayNames.GetIcon(TaskToolGroup.ToolName));
    }

    [TestMethod]
    public void ResolveToolGroups_SkipsOptInAndExcludesTaskOrchestrationAndTodo()
    {
        var registry = BuildRegistry(
            new FakePlugin("filesystem"),
            new FakePlugin("web"),
            new FakePlugin("task"),
            new FakePlugin("orchestration"),
            new FakePlugin("todo"),
            new FakePlugin("browser", isOptIn: true));
        var group = new TaskToolGroup(new RecordingRunner(), registry, new TaskToolOptions());

        var groups = group.ResolveToolGroups();

        CollectionAssert.AreEquivalent(new[] { "filesystem", "web" }, groups.ToArray());
    }

    [TestMethod]
    public async System.Threading.Tasks.Task DispatchAsync_EmptyPrompt_Fails()
    {
        var runner = new RecordingRunner();
        var group = new TaskToolGroup(runner, BuildRegistry(new FakePlugin("filesystem")), new TaskToolOptions());

        var result = await group.DispatchAsync("   ");

        Assert.IsFalse(result.IsSuccess);
        StringAssert.Contains(result.Message, "prompt 不能为空");
        Assert.IsNull(runner.LastRequest);
    }

    [TestMethod]
    public async System.Threading.Tasks.Task DispatchAsync_ReturnsRunnerOutputAndPassesToolGroups()
    {
        var runner = new RecordingRunner("子智能体结论");
        var group = new TaskToolGroup(
            runner, BuildRegistry(new FakePlugin("filesystem")), new TaskToolOptions(), @"D:\work");

        var result = await group.DispatchAsync(
            "统计仓库里的 .cs 文件数量",
            description: "统计文件数",
            agentType: "reviewer");

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual("子智能体结论", result.Data);
        Assert.IsNotNull(runner.LastRequest);
        CollectionAssert.AreEqual(new[] { "filesystem" }, runner.LastRequest!.ToolGroups.ToArray());
        StringAssert.Contains(runner.LastRequest.SystemPrompt, @"D:\work");
        StringAssert.Contains(runner.LastRequest.SystemPrompt, "reviewer");
        // Grep 示例必须同时给出 rootPath 与 filePattern，避免与产品的全库检索守卫冲突
        StringAssert.Contains(runner.LastRequest.SystemPrompt, "filePattern");
    }

    [TestMethod]
    public async System.Threading.Tasks.Task DispatchAsync_LongResult_IsTruncated()
    {
        var runner = new RecordingRunner(new string('x', 5000));
        var group = new TaskToolGroup(
            runner,
            BuildRegistry(new FakePlugin("filesystem")),
            new TaskToolOptions { MaxResultCharacters = 1000 });

        var result = await group.DispatchAsync("做点事");

        Assert.IsTrue(result.IsSuccess);
        StringAssert.Contains(result.Data, "结果已截断");
        StringAssert.Contains(result.Data, "5000");
        Assert.IsTrue(result.Data.Length < 5000);
    }

    [TestMethod]
    public async System.Threading.Tasks.Task DispatchAsync_EmptyRunnerOutput_Fails()
    {
        var runner = new RecordingRunner("   ");
        var group = new TaskToolGroup(runner, BuildRegistry(new FakePlugin("filesystem")), new TaskToolOptions());

        var result = await group.DispatchAsync("做点事");

        Assert.IsFalse(result.IsSuccess);
        StringAssert.Contains(result.Message, "没有返回任何文本结果");
    }

    [TestMethod]
    public async System.Threading.Tasks.Task DispatchAsync_PassesMaxIterationsToRunner()
    {
        var runner = new RecordingRunner("ok");
        var options = new TaskToolOptions { MaxIterations = 7, TimeoutSeconds = 0 };
        var group = new TaskToolGroup(runner, BuildRegistry(new FakePlugin("filesystem")), options);

        var result = await group.DispatchAsync("做点事");

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual((int?)7, runner.LastRequest!.MaxIterations);
    }

    [TestMethod]
    public async System.Threading.Tasks.Task DispatchAsync_ModelSuggestedMaxIterations_IsClamped()
    {
        var runner = new RecordingRunner("ok");
        var options = new TaskToolOptions
        {
            MaxIterations = 17,
            MaxIterationsCeiling = 100,
            TimeoutSeconds = 0
        };
        var group = new TaskToolGroup(runner, BuildRegistry(new FakePlugin("filesystem")), options);

        await group.DispatchAsync("做点事", maxIterations: 1);
        Assert.AreEqual((int?)5, runner.LastRequest!.MaxIterations, "低于下限应钳制到 5");

        await group.DispatchAsync("做点事", maxIterations: 500);
        Assert.AreEqual((int?)100, runner.LastRequest!.MaxIterations, "高于上限应按配置上限钳制");

        await group.DispatchAsync("做点事", maxIterations: 0);
        Assert.AreEqual((int?)17, runner.LastRequest!.MaxIterations, "非正数应回退宿主默认值");

        await group.DispatchAsync("做点事", maxIterations: 30);
        Assert.AreEqual((int?)30, runner.LastRequest!.MaxIterations, "范围内的建议值应原样采用");
    }

    [TestMethod]
    public async System.Threading.Tasks.Task DispatchAsync_PassesSubAgentOrigin()
    {
        var runner = new RecordingRunner("ok");
        var group = new TaskToolGroup(runner, BuildRegistry(new FakePlugin("filesystem")), new TaskToolOptions());

        var result = await group.DispatchAsync("做点事", description: "清单检查", agentType: "reviewer");

        Assert.IsTrue(result.IsSuccess);
        var origin = runner.LastRequest!.Origin;
        Assert.IsNotNull(origin);
        Assert.AreEqual(ToolConfirmationOrigin.SubAgentKind, origin.Kind);
        Assert.AreEqual("reviewer", origin.Role);
        Assert.AreEqual("清单检查", origin.Description);
        StringAssert.Contains(runner.LastRequest.SystemPrompt, "本次任务预算");
    }

    [TestMethod]
    public async System.Threading.Tasks.Task DispatchAsync_BudgetExceeded_ReturnsReadableFailure()
    {
        var runner = new DelegatingRunner(_ => throw new SubAgentBudgetExceededException(3));
        var group = new TaskToolGroup(runner, BuildRegistry(new FakePlugin("filesystem")), new TaskToolOptions());

        var result = await group.DispatchAsync("做点事");

        Assert.IsFalse(result.IsSuccess);
        StringAssert.Contains(result.Message, "最大模型调用轮次");
        StringAssert.Contains(result.Message, "3");
    }

    [TestMethod]
    public async System.Threading.Tasks.Task DispatchAsync_Timeout_ReturnsReadableFailure()
    {
        var runner = new DelegatingRunner(async _ =>
        {
            // 模拟卡在不响应取消令牌的工具/确认等待里的子智能体；Task 仍应按预算超时返回
            await System.Threading.Tasks.Task.Delay(TimeSpan.FromSeconds(10));
            return "never";
        });
        var options = new TaskToolOptions { TimeoutSeconds = 1 };
        var group = new TaskToolGroup(runner, BuildRegistry(new FakePlugin("filesystem")), options);
        var sw = System.Diagnostics.Stopwatch.StartNew();

        var result = await group.DispatchAsync("做点事");

        Assert.IsFalse(result.IsSuccess);
        StringAssert.Contains(result.Message, "超时");
        Assert.IsTrue(sw.ElapsedMilliseconds < 5000, $"超时后应及时返回，实际 {sw.ElapsedMilliseconds}ms");
    }

    [TestMethod]
    public async System.Threading.Tasks.Task IterationLimitChatClient_ExceedingBudget_ThrowsBudgetExceeded()
    {
        var inner = new ScriptedStreamClient();
        inner.Enqueue("a", null);
        inner.Enqueue("b", null);
        var client = new SubAgentIterationLimitChatClient(inner, maxIterations: 1);

        await foreach (var _ in client.GetStreamingResponseAsync(new[] { new ChatMessage(ChatRole.User, "hi") }))
        {
        }

        var ex = await Assert.ThrowsExactlyAsync<SubAgentBudgetExceededException>(async () =>
        {
            await foreach (var _ in client.GetStreamingResponseAsync(new[] { new ChatMessage(ChatRole.User, "hi") }))
            {
            }
        });

        Assert.AreEqual(1, ex.MaxIterations);
        StringAssert.Contains(ex.Message, "最大模型调用轮次");
    }

    [TestMethod]
    public async System.Threading.Tasks.Task DispatchAsync_GateRefuses_DoesNotRunRunner()
    {
        // 单回合收口软停窗口内拒绝新派发：在途子智能体享受宽限期，新派发只会白耗预算
        var runner = new RecordingRunner();
        var group = new TaskToolGroup(
            runner,
            BuildRegistry(new FakePlugin("filesystem")),
            new TaskToolOptions(),
            null,
            new RefusingGate());

        var result = await group.DispatchAsync("做点事");

        Assert.IsFalse(result.IsSuccess);
        StringAssert.Contains(result.Message, "不再派发新的子智能体任务");
        Assert.IsNull(runner.LastRequest, "闸门拒绝时不应执行子智能体");
    }

    [TestMethod]
    public async System.Threading.Tasks.Task DispatchAsync_GateAllows_RunsNormally()
    {
        var runner = new RecordingRunner("ok");
        var group = new TaskToolGroup(
            runner,
            BuildRegistry(new FakePlugin("filesystem")),
            new TaskToolOptions(),
            null,
            new AllowGate());

        var result = await group.DispatchAsync("做点事");

        Assert.IsTrue(result.IsSuccess);
        Assert.IsNotNull(runner.LastRequest);
    }

    private static ToolPluginRegistry BuildRegistry(params ILuBanToolPlugin[] plugins)
        => new(plugins, Microsoft.Extensions.Options.Options.Create(new LuBanAgentOptions()));

    private sealed class RecordingRunner(string? output = null) : ISubAgentTaskRunner
    {
        public TaskSubAgentRequest? LastRequest { get; private set; }

        public System.Threading.Tasks.Task<string> RunAsync(
            TaskSubAgentRequest request, CancellationToken cancellationToken = default)
        {
            LastRequest = request;
            return System.Threading.Tasks.Task.FromResult(output ?? "");
        }
    }

    private sealed class DelegatingRunner(Func<CancellationToken, System.Threading.Tasks.Task<string>> run) : ISubAgentTaskRunner
    {
        public System.Threading.Tasks.Task<string> RunAsync(
            TaskSubAgentRequest request, CancellationToken cancellationToken = default)
            => run(cancellationToken);
    }

    private sealed class RefusingGate : ISubAgentDispatchGate
    {
        public bool ShouldRefuseDispatch => true;
    }

    private sealed class AllowGate : ISubAgentDispatchGate
    {
        public bool ShouldRefuseDispatch => false;
    }

    private sealed class FakePlugin(string groupName, bool isOptIn = false) : ILuBanToolPlugin
    {
        public string GroupName => groupName;

        public string? Description => null;

        public bool IsOptIn => isOptIn;

        public bool IsEnabled(LuBanAgentOptions options) => true;

        public IReadOnlyList<AIFunction> GetTools(LuBan.DI.DiContainer sp, ToolGroupOptions? toolsOptions = null)
            => Array.Empty<AIFunction>();
    }
}