/****************************************************************************
*Copyright @ yswenli All Rights Reserved.
*CLR版本： .net10.0
*命名空间：LuBan.XTestProject
*文件名： WorkspaceAgentsMdUnitTest
*描述：工作区根目录 AGENTS.md 的注入范围与 Agent 缓存失效单元测试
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
/// 工作区根目录 AGENTS.md 只在建 Agent 时注入；内容变化后下一轮必须重建，
/// 子目录 AGENTS.md 不参与根工作区规约。
/// </summary>
[TestClass]
public class WorkspaceAgentsMdUnitTest
{
    private const string FileName = "AGENTS.md";

    [TestMethod]
    public void Prompt_LoadsRootAgentsMdOnly()
    {
        var root = CreateRoot();
        try
        {
            File.WriteAllText(Path.Combine(root, FileName), "根目录规约");
            var nested = Path.Combine(root, "repo");
            Directory.CreateDirectory(nested);
            File.WriteAllText(Path.Combine(nested, FileName), "子目录规约");

            var prompt = new AgentsProfile().Build(
                new WorkspaceDescriptor("w", "W", root, "normal"));

            StringAssert.Contains(prompt, "根目录规约");
            Assert.IsFalse(prompt.Contains("子目录规约", StringComparison.Ordinal),
                "AGENTS.md 只读取工作区根目录，不得递归注入子目录");
        }
        finally
        {
            DeleteRoot(root);
        }
    }

    [TestMethod]
    public void Prompt_ThrowsWhenRootAgentsMdUnreadable()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Inconclusive("文件独占语义只在 Windows 目标上验证");
            return;
        }

        var root = CreateRoot();
        try
        {
            var path = Path.Combine(root, FileName);
            File.WriteAllText(path, "不可读规约");
            var profile = new AgentsProfile();
            var workspace = new WorkspaceDescriptor("w", "W", root, "normal");

            using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                Assert.ThrowsExactly<InvalidOperationException>(() => profile.Build(workspace));
            }
        }
        finally
        {
            DeleteRoot(root);
        }
    }

    [TestMethod]
    public async Task AgentHost_RebuildsOnlyWhenRootAgentsMdContentChanges()
    {
        var root = CreateRoot();
        try
        {
            await using var services = Build(root);
            using var scope = services.CreateScope();
            var host = scope.ServiceProvider.GetRequiredService<IAgentHost>();
            var runtimes = scope.ServiceProvider.GetRequiredService<SessionRuntimeManager>();
            var profile = (CountingProfile)scope.ServiceProvider.GetRequiredService<IAgentProfile>();

            await ConsumeAsync(host, "s1");
            var first = runtimes.Get("s1")!.Agent;
            Assert.IsNotNull(first);
            Assert.AreEqual(1, profile.BuildCount);

            await ConsumeAsync(host, "s1");
            Assert.AreEqual(1, profile.BuildCount, "AGENTS.md 未变化时不得重建");
            Assert.AreSame(first, runtimes.Get("s1")!.Agent);

            var nested = Path.Combine(root, "repo");
            Directory.CreateDirectory(nested);
            File.WriteAllText(Path.Combine(nested, FileName), "子目录规约");
            await ConsumeAsync(host, "s1");
            Assert.AreEqual(1, profile.BuildCount, "子目录 AGENTS.md 不参与缓存版本");
            Assert.AreSame(first, runtimes.Get("s1")!.Agent);

            File.WriteAllText(Path.Combine(root, FileName), "第一版规约");
            await ConsumeAsync(host, "s1");
            Assert.AreEqual(2, profile.BuildCount, "根目录 AGENTS.md 变化后下一轮必须重建");
            var second = runtimes.Get("s1")!.Agent;
            Assert.AreNotSame(first, second);

            await ConsumeAsync(host, "s1");
            Assert.AreEqual(2, profile.BuildCount, "重建后内容不变，不得继续重建");
            Assert.AreSame(second, runtimes.Get("s1")!.Agent);

            File.WriteAllText(Path.Combine(root, FileName), "第二版规约");
            await ConsumeAsync(host, "s1");
            Assert.AreEqual(3, profile.BuildCount);
            var third = runtimes.Get("s1")!.Agent;
            Assert.AreNotSame(second, third);

            File.Delete(Path.Combine(root, FileName));
            await ConsumeAsync(host, "s1");
            Assert.AreEqual(4, profile.BuildCount, "根目录 AGENTS.md 删除后下一轮必须重建以移除旧规约");
            Assert.AreNotSame(third, runtimes.Get("s1")!.Agent);
        }
        finally
        {
            DeleteRoot(root);
        }
    }

    [TestMethod]
    public async Task AgentHost_KeepsCachedAgent_WhenAgentsMdTemporarilyUnreadable()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Inconclusive("文件独占语义只在 Windows 目标上验证");
            return;
        }

        var root = CreateRoot();
        try
        {
            var path = Path.Combine(root, FileName);
            File.WriteAllText(path, "稳定规约");
            await using var services = Build(root);
            using var scope = services.CreateScope();
            var host = scope.ServiceProvider.GetRequiredService<IAgentHost>();
            var runtimes = scope.ServiceProvider.GetRequiredService<SessionRuntimeManager>();
            var profile = (CountingProfile)scope.ServiceProvider.GetRequiredService<IAgentProfile>();

            await ConsumeAsync(host, "s1");
            var first = runtimes.Get("s1")!.Agent;
            Assert.AreEqual(1, profile.BuildCount);

            using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                await ConsumeAsync(host, "s1");
            }

            Assert.AreEqual(1, profile.BuildCount, "AGENTS.md 短暂不可读时不得重建并丢掉旧规约");
            Assert.AreSame(first, runtimes.Get("s1")!.Agent);
        }
        finally
        {
            DeleteRoot(root);
        }
    }

    [TestMethod]
    public async Task AgentHost_FirstBuildFails_WhenAgentsMdUnreadable()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Inconclusive("文件独占语义只在 Windows 目标上验证");
            return;
        }

        var root = CreateRoot();
        try
        {
            var path = Path.Combine(root, FileName);
            File.WriteAllText(path, "不可读规约");
            await using var services = Build(root);
            using var scope = services.CreateScope();
            var host = scope.ServiceProvider.GetRequiredService<IAgentHost>();
            var profile = (CountingProfile)scope.ServiceProvider.GetRequiredService<IAgentProfile>();

            using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                await Assert.ThrowsExactlyAsync<InvalidOperationException>(
                    () => ConsumeAsync(host, "s1"));
            }

            Assert.AreEqual(0, profile.BuildCount, "首次构建读不到 AGENTS.md 时不得静默按无规约构建");
        }
        finally
        {
            DeleteRoot(root);
        }
    }

    [TestMethod]
    public async Task GetVersionAsync_HonorsCancellation()
    {
        var root = CreateRoot();
        try
        {
            File.WriteAllText(Path.Combine(root, FileName), "规约");
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            await Assert.ThrowsExactlyAsync<OperationCanceledException>(
                () => WorkspaceAgentsMd.GetVersionAsync(root, cts.Token));
        }
        finally
        {
            DeleteRoot(root);
        }
    }

    [TestMethod]
    public async Task GetVersionAsync_InvalidPath_DoesNotThrow()
    {
        var invalidRoot = "C:\\bad" + '\0' + "path";

        var version = await WorkspaceAgentsMd.GetVersionAsync(invalidRoot, CancellationToken.None);

        Assert.IsTrue(version is null || version == WorkspaceAgentsMd.MissingVersion,
            "非法路径只应返回不可读/不存在，不能抛出异常阻断对话");
    }

    private static async Task ConsumeAsync(IAgentHost host, string sessionId)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await foreach (var _ in host.RunStreamingAsync(
            new AgentRunRequest { SessionId = sessionId, Input = "hi" }, cts.Token))
        {
        }
    }

    private static ServiceProvider Build(string workspaceRoot)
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
        services.AddSingleton<IChatClient, StubChatClient>();
        services.AsDiContainer().AddLuBanAgentDefaults(config);
        services.AddScoped<IAgentProfile, CountingProfile>();
        services.AsDiContainer().AddLuBanAgentHost();

        return services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true,
            ValidateOnBuild = true
        });
    }

    private static string CreateRoot()
    {
        var root = Path.Combine(
            Path.GetTempPath(), "luban-agentsmd-cache-test", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        return root;
    }

    private static void DeleteRoot(string root)
    {
        try
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
        catch
        {
            // 临时目录清理失败不影响测试结论
        }
    }

    private sealed class AgentsProfile : AgentProfileBase
    {
        public override string SystemPrompt => "测试人设";

        public override string[]? ToolGroups => null;

        public override string? RetrievalMode => null;

        protected override bool LoadWorkspaceAgentsMd => true;

        public string Build(WorkspaceDescriptor workspace)
            => BuildFullPrompt(workspace, new LuBan.AIAgent.Rules.RuleEngine([]));
    }

    private sealed class CountingProfile(IChatClient chatClient) : IAgentProfile
    {
        public int BuildCount { get; private set; }

        public string SystemPrompt => "测试人设";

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
        {
            BuildCount++;
            return Task.FromResult(new LuBanAgent(new ChatClientAgent(
                chatClient,
                new ChatClientAgentOptions
                {
                    Name = "TestAgent",
                    ChatOptions = new ChatOptions { Instructions = SystemPrompt }
                })));
        }
    }

    private sealed class StubChatClient : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
            => Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, "stub")));

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            yield return new ChatResponseUpdate(ChatRole.Assistant, "stub reply");
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose() { }
    }
}