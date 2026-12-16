/****************************************************************************
*Copyright @ yswenli All Rights Reserved.
*CLR版本： .net10.0
*命名空间：LuBan.XTestProject
*文件名： SkillPersistenceUnitTest
*描述：验证 Skill 模板经 role="skill" 持久化并在后续轮次以 System 消息持续注入
*
*****************************************************************************/
using LuBan.AIAgent.Abstractions;
using LuBan.AIAgent.Abstractions.Models;
using LuBan.AIAgent.Sessions;
using LuBan.AIAgent.Skills;
using LuBan.DI;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace LuBan.XTestProject;

[TestClass]
public class SkillPersistenceUnitTest
{
    private const string SkillId = "using-git-worktrees";

    private sealed class TestSkill : ISkill
    {
        public string Id => SkillId;
        public string Name => "Using Git Worktrees";
        public string Description => "测试技能";
        public string Category => "development";
        public IEnumerable<string> Examples => Array.Empty<string>();
        public IEnumerable<string> TriggerKeywords => Array.Empty<string>();
        public string? PromptTemplate => "步骤一：创建 worktree。\n输入：{input}";
        public Task<SkillResult> ExecuteAsync(SkillContext context, string input)
            => Task.FromResult(SkillResult.Ok("ok"));
    }

    private sealed class FakeSessionContext(string sessionId) : ISessionContext
    {
        public string? SessionId { get; } = sessionId;
        public string EffectiveRoot => "";
        public WorktreeSession? ActiveWorktree => null;
        public IReadOnlyList<string> AllowedRoots => Array.Empty<string>();
        public string ResolveTempDirectory() => Path.GetTempPath();
        public bool IsWithinEffectiveRoot(string path) => true;
    }

    private sealed class FakeSessionManager : ISessionManager
    {
        private long _nextId;

        public List<SessionMessage> Messages { get; } = new();

        public SessionInfo? CurrentSession => null;

        public Task<IEnumerable<SessionMessage>> GetActiveMessagesAsync(string sessionId)
            => Task.FromResult<IEnumerable<SessionMessage>>(Messages.ToList());

        public Task MarkMessagesCompactedAsync(string sessionId, IEnumerable<long> messageIds)
            => Task.CompletedTask;

        public Task<SessionMessage> AddMessageAsync(string sessionId, string role, string content, int? tokens = null,
            string? thinking = null, string? attachments = null, string? toolCalls = null, string? segments = null, int? durationMs = null)
        {
            var message = new SessionMessage
            {
                Id = ++_nextId,
                SessionId = sessionId,
                Role = role,
                Content = content,
                Tokens = tokens,
                CreatedAt = DateTime.Now
            };
            Messages.Add(message);
            return Task.FromResult(message);
        }

        public Task<SessionInfo> CreateSessionAsync(string? title = null, string? workspaceId = null)
            => throw new NotSupportedException();

        public Task<SessionInfo?> GetSessionAsync(string sessionId) => throw new NotSupportedException();

        public Task<IEnumerable<SessionInfo>> GetUserSessionsAsync() => throw new NotSupportedException();

        public Task UpdateSessionTitleAsync(string sessionId, string title) => throw new NotSupportedException();

        public Task DeleteSessionAsync(string sessionId) => throw new NotSupportedException();

        public Task<IEnumerable<SessionMessage>> GetMessagesAsync(string sessionId, int? limit = null)
            => throw new NotSupportedException();

        public Task<IEnumerable<SessionMessage>> GetLatestMessagesAsync(string sessionId, int count)
            => throw new NotSupportedException();

        public Task ClearMessagesAsync(string sessionId) => throw new NotSupportedException();

        public Task<SessionStats> GetSessionStatsAsync(string sessionId) => throw new NotSupportedException();

        public Task SetCurrentSessionAsync(string sessionId) => throw new NotSupportedException();

        public void ClearCurrentSession() => throw new NotSupportedException();

        public Task ClearAllSessionsAsync(string? workspaceId = null) => throw new NotSupportedException();

        public Task<GlobalSessionStats> GetGlobalStatsAsync(int? days = null) => throw new NotSupportedException();
    }

    private sealed class ThrowingChatClient : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
            => throw new NotSupportedException("用例只构建历史，不发起模型调用");

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            yield return new ChatResponseUpdate(ChatRole.Assistant, "");
            await Task.CompletedTask;
        }

        public object? GetService(Type serviceType, object? objectKey = null) => null;

        public void Dispose() { }
    }

    private static SessionChatHistoryProvider NewProvider(FakeSessionManager manager)
    {
        var services = new DiContainer()
            .AddSingleton<SkillRegistry>(new SkillRegistry(new ISkill[] { new TestSkill() }))
            .Build(validateScopes: false, validateOnBuild: false);

        return new SessionChatHistoryProvider(
            new FakeSessionContext("s-1"),
            manager,
            chatClient: null!,
            ruleEngine: null,
            services: services);
    }

    private static async Task<List<ChatMessage>> BuildHistoryAsync(SessionChatHistoryProvider provider, string userText)
    {
        var request = new[] { new ChatMessage(ChatRole.User, userText) };

#pragma warning disable MAAI001
        var context = new ChatHistoryProvider.InvokingContext(
            new ChatClientAgent(new ThrowingChatClient()), null, request);
#pragma warning restore MAAI001

        var feed = (await provider.InvokingAsync(context, CancellationToken.None)).ToList();
        return feed.Take(feed.Count - request.Length).ToList();
    }

    [TestMethod]
    public async Task 用户提及技能时持久化为skill角色并当轮注入模板()
    {
        var manager = new FakeSessionManager();
        var provider = NewProvider(manager);

        var history = await BuildHistoryAsync(provider, $"请按 @{SkillId} 开始任务");

        Assert.AreEqual(1, manager.Messages.Count, "应写入一条 role=skill 的持久化记录");
        Assert.AreEqual("skill", manager.Messages[0].Role);
        StringAssert.Contains(manager.Messages[0].Content, $"\"Id\":\"{SkillId}\"");

        var skillSystem = history.SingleOrDefault(m => m.Role == ChatRole.System && m.Text!.Contains("已加载 Skill"));
        Assert.IsNotNull(skillSystem, "当轮应以 System 消息注入技能模板");
        StringAssert.Contains(skillSystem.Text, "步骤一：创建 worktree");
        StringAssert.Contains(skillSystem.Text, "<用户问题>", "{input} 占位符应被替换");
    }

    [TestMethod]
    public async Task 后续轮次不再提及技能时仍从持久化记录注入模板且不重复写库()
    {
        var manager = new FakeSessionManager();
        var first = NewProvider(manager);
        await BuildHistoryAsync(first, $"请按 @{SkillId} 开始任务");
        Assert.AreEqual(1, manager.Messages.Count);

        // 模拟下一轮：provider 重建，会话里只有 role=skill 记录，用户输入不再提及技能
        var second = NewProvider(manager);
        var history = await BuildHistoryAsync(second, "开工");

        Assert.AreEqual(1, manager.Messages.Count, "已持久化的技能不应重复写库");
        var skillSystem = history.SingleOrDefault(m => m.Role == ChatRole.System && m.Text!.Contains("已加载 Skill"));
        Assert.IsNotNull(skillSystem, "后续轮次应继续注入已加载技能模板");
        StringAssert.Contains(skillSystem.Text, "步骤一：创建 worktree");
        StringAssert.Contains(skillSystem.Text, SkillId);
    }

    [TestMethod]
    public async Task 未匹配到技能的提及不写库也不注入()
    {
        var manager = new FakeSessionManager();
        var provider = NewProvider(manager);

        var history = await BuildHistoryAsync(provider, "请按 @not-a-skill 开始任务");

        Assert.AreEqual(0, manager.Messages.Count);
        Assert.IsFalse(history.Any(m => m.Role == ChatRole.System));
    }
}
