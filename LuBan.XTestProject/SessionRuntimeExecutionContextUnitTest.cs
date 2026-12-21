/****************************************************************************
  _           ____                ______                     __          __        _
 | |         |  _ \              |  ____|                    \ \        / /       | |
 | |    _   _| |_) | __ _ _ __   | |__ _ __ __ _ _ __ ___  __\ \  /\  / /__  _ __| | __
 | |   | | | |  _ < / _` | '_ \  |  __| '__/ _` | '_ ` _ \ / _ \ \/  \/ / _ \| '__| |/ /
 | |___| |_| | |_) | (_| | | | |_| |  | | | (_| | | | | | |  __/\  /\  / (_) | |  |   <
 |______\__,_|____/ \__,_|_| |_(_)_|  |_|  \__,_|_| |_| |_|\___| \/  \/ \___/|_|  |_|\_\
*Copyright @ yswenli All Rights Reserved.
*CLR版本： .net10.0
*机器名称：WALLE
*命名空间：LuBan.XTestProject
*文件名： SessionRuntimeExecutionContextUnitTest
*版本号： V1.0.0.0
*创建人： yswenli
*创建时间：2026/12/21
*描述：SessionRuntime 回合级 ExecutionContext 捕获单元测试：
*运行循环在 Start() 时快照的上下文里启动，之后入队的回合仍应看到入队方流程上设置的 AsyncLocal。
*
*****************************************************************************/

using LuBan.AIAgent;
using LuBan.AIAgent.Hosting;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LuBan.XTestProject;

/// <summary>
/// <see cref="SessionRuntime"/> 回合执行上下文语义：运行循环只在启动时快照一次 ExecutionContext，
/// 回合的 AsyncLocal 上下文必须在入队时按回合捕获、并在运行循环里恢复，不能依赖循环启动时机。
/// </summary>
[TestClass]
public class SessionRuntimeExecutionContextUnitTest
{
    private static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(10);

    /// <summary>模拟产品侧 TokenBudgetScope.SessionId 一类的与会话相关的 AsyncLocal。</summary>
    private static readonly AsyncLocal<string?> AmbientSessionId = new();

    [TestMethod]
    public async Task Turn_SeesCallerAmbient_EvenWhenRuntimeStartedOutsideScope()
    {
        var root = CreateWorkspaceRoot();
        var chat = new RecordingChatClient();
        await using var sp = Build(root, chat);

        using var scope = sp.CreateScope();
        var host = scope.ServiceProvider.GetRequiredService<IAgentHost>();
        var runtimes = scope.ServiceProvider.GetRequiredService<SessionRuntimeManager>();

        // 关键复现条件：运行循环在没有 AmbientSessionId 的上下文里启动（模拟旧实现中
        // runtime 早于带 scope 的回合创建，Start() 快照的 EC 永远不含会话上下文）。
        var runtime = runtimes.GetOrCreate("s-new", "local", "default", root);
        Assert.IsNotNull(runtime);

        // 入队方在流程上写入 AsyncLocal（模拟 AutoNameAgentHost 在调用内层前的 Enter）。
        await RunTurnUnderAmbientAsync(host, "s-new", "sid-new");

        Assert.AreEqual("sid-new", chat.ObservedAmbient,
            "回合执行期间必须能看到入队方流程上设置的 AsyncLocal（不能被 Start() 时的空上下文覆盖）");
    }

    [TestMethod]
    public async Task Turn_CapturesAmbientPerTurn_NotOnceAtLoopStart()
    {
        var root = CreateWorkspaceRoot();
        var chat = new RecordingChatClient();
        await using var sp = Build(root, chat);

        using var scope = sp.CreateScope();
        var host = scope.ServiceProvider.GetRequiredService<IAgentHost>();
        var runtimes = scope.ServiceProvider.GetRequiredService<SessionRuntimeManager>();

        // 同样在空上下文里先启动循环；后续两个回合使用同一 runtime，但各自的入队方上下文不同。
        runtimes.GetOrCreate("s2", "local", "default", root);

        await RunTurnUnderAmbientAsync(host, "s2", "sid-turn-1");
        Assert.AreEqual("sid-turn-1", chat.ObservedAmbient, "第 1 回合应看到自己的入队方上下文");

        await RunTurnUnderAmbientAsync(host, "s2", "sid-turn-2");
        Assert.AreEqual("sid-turn-2", chat.ObservedAmbient, "第 2 回合应看到自己的入队方上下文（按回合捕获而非循环启动时一次快照）");

        // 回合结束后不应残留上一个回合的上下文
        Assert.IsNull(AmbientSessionId.Value, "测试流程自身的 AsyncLocal 不应被回合内的写入污染");
    }

    [TestMethod]
    public async Task Turn_FallsBackToRefreshedBaseContext_WhenEnqueueCapturedNull()
    {
        var root = CreateWorkspaceRoot();
        var chat = new RecordingChatClient();
        await using var sp = Build(root, chat);

        using var scope = sp.CreateScope();
        var runtimes = scope.ServiceProvider.GetRequiredService<SessionRuntimeManager>();

        // 先在没有回合上下文时创建并启动运行循环：循环 EC 从此固定为空。
        var runtime = runtimes.GetOrCreate("s4", "local", "default", root);

        // 模拟回合入口在作用域里刷新基础上下文（AutoNameAgentHost 的兜底路径）。
        var previous = AmbientSessionId.Value;
        AmbientSessionId.Value = "sid-base";
        try
        {
            runtime.UpdateBaseExecutionContext(ExecutionContext.Capture());
        }
        finally
        {
            AmbientSessionId.Value = previous;
        }

        var observed = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var turn = new RuntimeTurn
        {
            Text = "hi",
            RunAsync = (_, _) =>
            {
                observed.TrySetResult(AmbientSessionId.Value);
                return Task.CompletedTask;
            }
        };

        // 复现「入队侧捕获缺失」：抑制流后 EnqueueAsync 里的 Capture() 返回 null，
        // 只能靠 UpdateBaseExecutionContext 刷新的基础上下文兜底。
        using (ExecutionContext.SuppressFlow())
        {
            await runtime.EnqueueAsync(turn);
        }

        var completed = await Task.WhenAny(observed.Task, Task.Delay(WaitTimeout)) == observed.Task;
        Assert.IsTrue(completed, "回合应在超时前完成");
        Assert.AreEqual("sid-base", await observed.Task,
            "入队侧未捕获上下文时，回合必须回退到 UpdateBaseExecutionContext 刷新的基础上下文");
    }

    [TestMethod]
    public async Task Turn_WithoutAmbient_StillRunsWithNullContext()
    {
        var root = CreateWorkspaceRoot();
        var chat = new RecordingChatClient();
        await using var sp = Build(root, chat);

        using var scope = sp.CreateScope();
        var host = scope.ServiceProvider.GetRequiredService<IAgentHost>();
        var runtimes = scope.ServiceProvider.GetRequiredService<SessionRuntimeManager>();
        runtimes.GetOrCreate("s3", "local", "default", root);

        // 没有任何 AmbientSessionId 的普通流程也能正常跑完（ExecutionContext 为空/无该值时退化为 null）。
        await RunTurnUnderAmbientAsync(host, "s3", ambient: null);

        Assert.IsNull(chat.ObservedAmbient);
        Assert.IsTrue(chat.CallCount > 0, "回合应正常完成模型调用");
    }

    private static async Task RunTurnUnderAmbientAsync(IAgentHost host, string sessionId, string? ambient)
    {
        var previous = AmbientSessionId.Value;
        AmbientSessionId.Value = ambient;
        try
        {
            using var cts = new CancellationTokenSource(WaitTimeout);
            await foreach (var _ in host.RunStreamingAsync(
                new AgentRunRequest { SessionId = sessionId, Input = "hi" }, cts.Token))
            {
            }
        }
        finally
        {
            AmbientSessionId.Value = previous;
        }
    }

    private static string CreateWorkspaceRoot()
    {
        var root = Path.Combine(Path.GetTempPath(), "luban-sessionruntime-ec-test", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        return root;
    }

    private static ServiceProvider Build(string workspaceRoot, RecordingChatClient chatClient)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["LuBanAgent:WorkspaceRoot"] = workspaceRoot,
                ["LuBanAgent:DefaultModel"] = "test:stub"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(config);
        services.AddLogging();
        services.AddSingleton<IChatClient>(chatClient);
        services.AsDiContainer().AddLuBanAgentDefaults(config);
        services.AddScoped<IAgentProfile>(_ => new FakeProfile(chatClient));
        services.AsDiContainer().AddLuBanAgentHost();

        return services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true,
            ValidateOnBuild = true
        });
    }

    private sealed class FakeProfile(IChatClient chatClient) : IAgentProfile
    {
        public string SystemPrompt => "test";

        public string[]? ToolGroups => null;

        public string? RetrievalMode => null;

        public Task<LuBanAgent> CreateAgentAsync(
            ILuBanAgentFactory factory,
            string modelName,
            WorkspaceDescriptor workspace,
            LuBan.AIAgent.Rules.RuleEngine ruleEngine,
            LuBan.AIAgent.Abstractions.ToolPluginRegistry pluginRegistry,
            LuBan.AIAgent.Skills.SkillRegistry skillRegistry,
            LuBan.AIAgent.MCP.MCPRegistry mcpRegistry,
            CancellationToken ct = default,
            AgentBuildOverrides? overrides = null)
            => Task.FromResult(new LuBanAgent(new ChatClientAgent(chatClient, new ChatClientAgentOptions
            {
                Name = "TestAgent",
                ChatOptions = new ChatOptions { Instructions = SystemPrompt }
            })));
    }

    /// <summary>记录调用时所见 AsyncLocal 的桩客户端。</summary>
    private sealed class RecordingChatClient : IChatClient
    {
        public string? ObservedAmbient { get; private set; }

        public int CallCount { get; private set; }

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            Record();
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, "stub")));
        }

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            Record();
            await Task.Yield();
            // 恢复上下文后首个 await 的续体也必须仍看得到同一值。
            Record();
            yield return new ChatResponseUpdate(ChatRole.Assistant, "stub reply");
        }

        private void Record()
        {
            CallCount++;
            ObservedAmbient = AmbientSessionId.Value;
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose() { }
    }
}