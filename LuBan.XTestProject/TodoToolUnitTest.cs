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
*文件名： TodoToolUnitTest
*描述：验证 TodoWrite 的 replace/merge 契约、id 分配、no-op 不发事件与并发串行
*
*****************************************************************************/
using LuBan.AIAgent.Tools.Todo;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace LuBan.XTestProject;

[TestClass]
public class TodoToolUnitTest
{
    private sealed class Fixture
    {
        public InMemoryTodoStateStore Store { get; } = new();
        public TodoChangeNotifier Notifier { get; } = new();
        public string Scope { get; } = "scope-" + Guid.NewGuid().ToString("N");
        public TodoToolGroup Group { get; }

        public Fixture(ITodoStateStore? store = null)
        {
            Group = new TodoToolGroup(store ?? Store, Notifier, () => Scope);
        }
    }

    private static async Task<TodoState?> GetStateAsync(Fixture fixture)
        => await fixture.Store.GetAsync(fixture.Scope);

    [TestMethod]
    public async Task TodoWriteAsync_RendersItemsAndCountsCompleted()
    {
        var fixture = new Fixture();

        var result = await fixture.Group.TodoWriteAsync(
        [
            new TodoItem { Content = "补单元测试", Status = "completed" },
            new TodoItem { Content = "补文档", Status = "pending" },
        ], mode: "replace");

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual("待办已更新：1/2 已完成", result.Message);
        StringAssert.Contains(result.Data, "待办清单（1/2 已完成）");
        StringAssert.Contains(result.Data, "- [t1] [x] 补单元测试");
        StringAssert.Contains(result.Data, "- [t2] [ ] 补文档");
    }

    [TestMethod]
    public async Task TodoWriteAsync_InProgressItemShowsActiveForm()
    {
        var fixture = new Fixture();

        var result = await fixture.Group.TodoWriteAsync(
        [
            new TodoItem { Content = "补单元测试", Status = "in_progress", ActiveForm = "正在补单元测试" },
        ], mode: "replace");

        Assert.IsTrue(result.IsSuccess);
        StringAssert.Contains(result.Data, "- [t1] [~] 补单元测试（正在补单元测试）");
    }

    [TestMethod]
    public async Task TodoWriteAsync_EmptyList_ClearsList()
    {
        var fixture = new Fixture();
        await fixture.Group.TodoWriteAsync(
            [new TodoItem { Content = "补单元测试", Status = "pending" }], mode: "replace");
        fixture.Notifier.Clear();

        var result = await fixture.Group.TodoWriteAsync([], mode: "replace");

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual("待办清单已清空", result.Message);
        StringAssert.Contains(result.Data, "待办清单已清空");
        var state = await GetStateAsync(fixture);
        Assert.IsNotNull(state);
        Assert.AreEqual(0, state!.Todos.Count);
        Assert.AreEqual(2, state.Revision);
        var drained = fixture.Notifier.Drain();
        Assert.AreEqual(1, drained.Count);
        Assert.AreEqual(2, drained[0].Revision);
        Assert.AreEqual(0, drained[0].Todos.Count);
    }

    [TestMethod]
    public async Task TodoWriteAsync_UnknownStatus_FallsBackToPendingAndWarns()
    {
        var fixture = new Fixture();

        var result = await fixture.Group.TodoWriteAsync(
        [
            new TodoItem { Content = "补文档", Status = "blocked" },
        ], mode: "replace");

        Assert.IsTrue(result.IsSuccess);
        StringAssert.Contains(result.Data, "- [t1] [ ] 补文档");
        StringAssert.Contains(result.Data, "blocked");
    }

    [TestMethod]
    public async Task TodoWriteAsync_EmptyContent_Fails()
    {
        var fixture = new Fixture();

        var result = await fixture.Group.TodoWriteAsync(
        [
            new TodoItem { Content = "  ", Status = "pending" },
        ], mode: "replace");

        Assert.IsFalse(result.IsSuccess);
        StringAssert.Contains(result.Message, "待办内容不能为空");
    }

    [TestMethod]
    public async Task TodoWriteAsync_MissingMode_Fails()
    {
        var fixture = new Fixture();

        var result = await fixture.Group.TodoWriteAsync([new TodoItem { Content = "补文档" }], mode: null);

        Assert.IsFalse(result.IsSuccess);
        StringAssert.Contains(result.Message, "mode 必填");
        Assert.IsNull(await GetStateAsync(fixture));
        Assert.AreEqual(0, fixture.Notifier.Drain().Count);
    }

    [TestMethod]
    public async Task TodoWriteAsync_UnknownMode_Fails()
    {
        var fixture = new Fixture();

        var result = await fixture.Group.TodoWriteAsync([new TodoItem { Content = "补文档" }], mode: "append");

        Assert.IsFalse(result.IsSuccess);
        StringAssert.Contains(result.Message, "replace");
        Assert.IsFalse((await fixture.Group.TodoWriteAsync([new TodoItem { Content = "补文档" }], mode: "merge")).IsSuccess,
            "空清单上的 merge 未命中应失败");
    }

    [TestMethod]
    public async Task TodoWriteAsync_Replace_AssignsStableIdsAndNeverReuses()
    {
        var fixture = new Fixture();

        var first = await fixture.Group.TodoWriteAsync(
        [
            new TodoItem { Content = "A", Status = "pending" },
            new TodoItem { Content = "B", Status = "pending" },
        ], mode: "replace");
        StringAssert.Contains(first.Data, "- [t1] [ ] A");
        StringAssert.Contains(first.Data, "- [t2] [ ] B");

        // 保留项按 content 继承 id，新增项分配新 id
        var second = await fixture.Group.TodoWriteAsync(
        [
            new TodoItem { Content = "B", Status = "pending" },
            new TodoItem { Content = "C", Status = "pending" },
        ], mode: "replace");
        StringAssert.Contains(second.Data, "- [t2] [ ] B");
        StringAssert.Contains(second.Data, "- [t3] [ ] C");

        // 删除后再加回同名项不会复用旧 id
        var third = await fixture.Group.TodoWriteAsync(
        [
            new TodoItem { Content = "C", Status = "pending" },
            new TodoItem { Content = "A", Status = "pending" },
        ], mode: "replace");
        StringAssert.Contains(third.Data, "- [t3] [ ] C");
        StringAssert.Contains(third.Data, "- [t4] [ ] A");

        // 清空后再新建，序号继续递增
        await fixture.Group.TodoWriteAsync([], mode: "replace");
        var fourth = await fixture.Group.TodoWriteAsync(
            [new TodoItem { Content = "D", Status = "pending" }], mode: "replace");
        StringAssert.Contains(fourth.Data, "- [t5] [ ] D");
    }

    [TestMethod]
    public async Task TodoWriteAsync_Replace_DuplicateContentFails()
    {
        var fixture = new Fixture();

        var result = await fixture.Group.TodoWriteAsync(
        [
            new TodoItem { Content = "补测试", Status = "pending" },
            new TodoItem { Content = " 补测试 ", Status = "completed" },
        ], mode: "replace");

        Assert.IsFalse(result.IsSuccess);
        StringAssert.Contains(result.Message, "重复");
    }

    [TestMethod]
    public async Task TodoWriteAsync_Replace_RespectsMaxItems()
    {
        var fixture = new Fixture();
        var items = Enumerable.Range(1, TodoToolGroup.MaxItems + 1)
            .Select(i => new TodoItem { Content = "步骤" + i, Status = "pending" })
            .ToList();

        var tooMany = await fixture.Group.TodoWriteAsync(items, mode: "replace");
        Assert.IsFalse(tooMany.IsSuccess);
        StringAssert.Contains(tooMany.Message, TodoToolGroup.MaxItems.ToString());

        var justRight = await fixture.Group.TodoWriteAsync(items.Take(TodoToolGroup.MaxItems).ToList(), mode: "replace");
        Assert.IsTrue(justRight.IsSuccess);
    }

    [TestMethod]
    public async Task TodoWriteAsync_Merge_OnlyChangesSpecifiedItemsAndKeepsRest()
    {
        var fixture = new Fixture();
        await fixture.Group.TodoWriteAsync(
        [
            new TodoItem { Content = "补单元测试", Status = "pending" },
            new TodoItem { Content = "补文档", Status = "pending" },
        ], mode: "replace");

        var merged = await fixture.Group.TodoWriteAsync(
            [new TodoItem { Id = "t1", Status = "completed" }], mode: "merge");

        Assert.IsTrue(merged.IsSuccess);
        Assert.AreEqual("待办已更新：1/2 已完成", merged.Message);
        StringAssert.Contains(merged.Data, "- [t1] [x] 补单元测试");
        StringAssert.Contains(merged.Data, "- [t2] [ ] 补文档");
        var state = await GetStateAsync(fixture);
        Assert.AreEqual(2, state!.Revision);
    }

    [TestMethod]
    public async Task TodoWriteAsync_Merge_MatchesNormalizedContent()
    {
        var fixture = new Fixture();
        await fixture.Group.TodoWriteAsync(
            [new TodoItem { Content = "Write Docs", Status = "pending" }], mode: "replace");

        // 全角 + 多空白 + 大小写差异都按同一项匹配
        var merged = await fixture.Group.TodoWriteAsync(
            [new TodoItem { Content = "  ｗｒｉｔｅ   Ｄｏｃｓ ", Status = "in_progress", ActiveForm = "写文档" }],
            mode: "merge");

        Assert.IsTrue(merged.IsSuccess);
        StringAssert.Contains(merged.Data, "- [t1] [~] Write Docs（写文档）");
        var state = await GetStateAsync(fixture);
        Assert.AreEqual("Write Docs", state!.Todos[0].Content, "匹配成功也不得改写展示文本");
    }

    [TestMethod]
    public async Task TodoWriteAsync_Merge_UnknownItemFailsAndStateUnchanged()
    {
        var fixture = new Fixture();
        await fixture.Group.TodoWriteAsync(
            [new TodoItem { Content = "补单元测试", Status = "pending" }], mode: "replace");
        fixture.Notifier.Clear();

        var merged = await fixture.Group.TodoWriteAsync(
            [new TodoItem { Content = "新任务", Status = "completed" }], mode: "merge");

        Assert.IsFalse(merged.IsSuccess);
        StringAssert.Contains(merged.Message, "replace");
        StringAssert.Contains(merged.Message, "当前清单");
        StringAssert.Contains(merged.Message, "[t1]");
        var state = await GetStateAsync(fixture);
        Assert.AreEqual(1, state!.Revision);
        Assert.AreEqual("补单元测试", state.Todos[0].Content);
        Assert.AreEqual("pending", state.Todos[0].Status);
        Assert.AreEqual(0, fixture.Notifier.Drain().Count);
    }

    [TestMethod]
    public async Task TodoWriteAsync_Merge_WithIdContentChangeFails()
    {
        var fixture = new Fixture();
        await fixture.Group.TodoWriteAsync(
            [new TodoItem { Content = "补单元测试", Status = "pending" }], mode: "replace");

        var merged = await fixture.Group.TodoWriteAsync(
            [new TodoItem { Id = "t1", Content = "改名任务", Status = "completed" }], mode: "merge");

        Assert.IsFalse(merged.IsSuccess);
        StringAssert.Contains(merged.Message, "不能修改待办内容");
        var state = await GetStateAsync(fixture);
        Assert.AreEqual(1, state!.Revision);
        Assert.AreEqual("pending", state.Todos[0].Status);
    }

    [TestMethod]
    public async Task TodoWriteAsync_Merge_EmptyIsNoOpAndDoesNotBumpRevision()
    {
        var fixture = new Fixture();
        await fixture.Group.TodoWriteAsync(
            [new TodoItem { Content = "补单元测试", Status = "pending" }], mode: "replace");
        fixture.Notifier.Clear();

        var merged = await fixture.Group.TodoWriteAsync([], mode: "merge");

        Assert.IsTrue(merged.IsSuccess);
        Assert.AreEqual("清单未变化", merged.Message);
        var state = await GetStateAsync(fixture);
        Assert.AreEqual(1, state!.Revision);
        Assert.AreEqual(0, fixture.Notifier.Drain().Count);
    }

    [TestMethod]
    public async Task TodoWriteAsync_Merge_SameValueIsNoOp()
    {
        var fixture = new Fixture();
        await fixture.Group.TodoWriteAsync(
            [new TodoItem { Content = "补单元测试", Status = "pending" }], mode: "replace");
        fixture.Notifier.Clear();

        var merged = await fixture.Group.TodoWriteAsync(
            [new TodoItem { Id = "t1", Status = "pending" }], mode: "merge");

        Assert.IsTrue(merged.IsSuccess);
        Assert.AreEqual("清单未变化", merged.Message);
        Assert.AreEqual(1, (await GetStateAsync(fixture))!.Revision);
        Assert.AreEqual(0, fixture.Notifier.Drain().Count);
    }

    [TestMethod]
    public async Task TodoWriteAsync_Merge_RemoveCompleted()
    {
        var fixture = new Fixture();
        await fixture.Group.TodoWriteAsync(
        [
            new TodoItem { Content = "补单元测试", Status = "completed" },
            new TodoItem { Content = "补文档", Status = "pending" },
        ], mode: "replace");

        var merged = await fixture.Group.TodoWriteAsync(
            [new TodoItem { Id = "t2", Status = "in_progress", ActiveForm = "正在补文档" }],
            mode: "merge",
            removeCompleted: true);

        Assert.IsTrue(merged.IsSuccess);
        Assert.IsFalse(merged.Data!.Contains("补单元测试"), "removeCompleted 应剔除已完成项");
        StringAssert.Contains(merged.Data!, "正在补文档");
    }

    [TestMethod]
    public async Task TodoWriteAsync_EmptyReplaceOnEmptyState_DoesNotCreateStateOrEvent()
    {
        var fixture = new Fixture();

        var result = await fixture.Group.TodoWriteAsync([], mode: "replace");

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual("清单未变化", result.Message);
        Assert.IsNull(await GetStateAsync(fixture));
        Assert.AreEqual(0, fixture.Notifier.Drain().Count);
    }

    [TestMethod]
    public async Task TodoWriteAsync_ConcurrentCallsAreSerialized()
    {
        var fixture = new Fixture();
        await fixture.Group.TodoWriteAsync(
        [
            new TodoItem { Content = "甲", Status = "pending" },
            new TodoItem { Content = "乙", Status = "pending" },
        ], mode: "replace");
        fixture.Notifier.Clear();

        var results = await Task.WhenAll(
            fixture.Group.TodoWriteAsync([new TodoItem { Id = "t1", Status = "completed" }], mode: "merge"),
            fixture.Group.TodoWriteAsync([new TodoItem { Id = "t2", Status = "in_progress", ActiveForm = "正在乙" }], mode: "merge"));

        Assert.IsTrue(results.All(r => r.IsSuccess), "并发 merge 应按会话串行，均基于最新状态成功");
        var state = await GetStateAsync(fixture);
        Assert.AreEqual(3, state!.Revision);
        Assert.AreEqual("completed", state.Todos[0].Status);
        Assert.AreEqual("in_progress", state.Todos[1].Status);
        var drained = fixture.Notifier.Drain();
        Assert.AreEqual(2, drained.Count);
        Assert.AreEqual(2, drained[0].Revision);
        Assert.AreEqual(3, drained[1].Revision);
    }

    [TestMethod]
    public async Task TodoWriteAsync_CasConflict_RetriesOnceAndSucceeds()
    {
        var inner = new InMemoryTodoStateStore();
        var group = new TodoToolGroup(new ConflictOnceStore(inner), null, () => "scope-" + Guid.NewGuid().ToString("N"));

        var result = await group.TodoWriteAsync(
            [new TodoItem { Content = "补单元测试", Status = "pending" }], mode: "replace");

        Assert.IsTrue(result.IsSuccess, "CAS 冲突应重读后重试一次");
        StringAssert.Contains(result.Data, "- [t1] [ ] 补单元测试");
    }

    private sealed class ConflictOnceStore(ITodoStateStore inner) : ITodoStateStore
    {
        private bool _conflicted;

        public Task<TodoState?> GetAsync(string sessionId, CancellationToken cancellationToken = default)
            => inner.GetAsync(sessionId, cancellationToken);

        public Task<bool> CommitAsync(string sessionId, int expectedRevision, TodoState newState, CancellationToken cancellationToken = default)
        {
            if (!_conflicted)
            {
                _conflicted = true;
                return Task.FromResult(false);
            }
            return inner.CommitAsync(sessionId, expectedRevision, newState, cancellationToken);
        }

        public Task DeleteAsync(string sessionId, CancellationToken cancellationToken = default)
            => inner.DeleteAsync(sessionId, cancellationToken);
    }
}
