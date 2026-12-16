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
*描述：验证 Task 工具的子代理工具组解析、结果截断与参数校验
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
        var runner = new RecordingRunner("子代理结论");
        var group = new TaskToolGroup(
            runner, BuildRegistry(new FakePlugin("filesystem")), new TaskToolOptions(), @"D:\work");

        var result = await group.DispatchAsync(
            "统计仓库里的 .cs 文件数量",
            description: "统计文件数",
            agentType: "reviewer");

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual("子代理结论", result.Data);
        Assert.IsNotNull(runner.LastRequest);
        CollectionAssert.AreEqual(new[] { "filesystem" }, runner.LastRequest!.ToolGroups.ToArray());
        StringAssert.Contains(runner.LastRequest.SystemPrompt, @"D:\work");
        StringAssert.Contains(runner.LastRequest.SystemPrompt, "reviewer");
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