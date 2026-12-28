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
*命名空间：LuBan.XTestProject
*文件名： AgentEventProtocolUnitTest
*版本号： V1.0.0.0
*唯一标识：c5d2f8a1-6e04-4b79-a3c8-7f1e9d0b2a56
*当前的用户域：WALLE
*创建人：yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/10/29
*描述：事件帧映射单元测试
*
*=================================================
*修改标记
*修改时间：2026/10/29
*修改人： yswenli
*版本号： V1.0.0.0
*描述：事件帧映射单元测试
*
*****************************************************************************/

using LuBan.AIAgent.Abstractions;
using LuBan.AIAgent.Hosting;
using LuBan.AIAgent.Orchestration.Models;
using LuBan.AIAgent.Protocol;
using LuBan.AIAgent.Tools.Todo;

namespace LuBan.XTestProject;

[TestClass]
public class AgentEventProtocolUnitTest
{
    [TestMethod]
    public void TextDelta_MapsToCamelCaseName_WithDeltaAndRound()
    {
        var frame = AgentEventProtocol.ToFrame(new TextDeltaEvent("hi") { LlmRound = 2 });

        Assert.IsNotNull(frame);
        Assert.AreEqual("text.delta", frame!.Name);
        var payload = AgentEventProtocol.SerializePayload(frame.Payload);
        StringAssert.Contains(payload, "\"delta\":\"hi\"");
        StringAssert.Contains(payload, "\"llmRound\":2");
    }

    [TestMethod]
    public void ThinkingDelta_MapsToThinkDelta()
    {
        var at = DateTimeOffset.FromUnixTimeMilliseconds(1_750_000_000_000);
        var frame = AgentEventProtocol.ToFrame(new ThinkingDeltaEvent("t") { At = at });

        Assert.AreEqual("think.delta", frame!.Name);
        // 前端按相邻帧的 at 之差计算思考/工具耗时
        StringAssert.Contains(AgentEventProtocol.SerializePayload(frame.Payload), "\"at\":1750000000000");
    }

    [TestMethod]
    public void ToolEvents_MapToDottedNames()
    {
        Assert.AreEqual("tool.started", AgentEventProtocol.ToFrame(
            new ToolCallStartedEvent("DeleteFileAsync", "call-1", new Dictionary<string, object?>()))!.Name);
        Assert.AreEqual("tool.completed", AgentEventProtocol.ToFrame(
            new ToolCallCompletedEvent("call-1", "ok"))!.Name);
        Assert.AreEqual("tool.failed", AgentEventProtocol.ToFrame(
            new ToolCallFailedEvent("call-1", "boom"))!.Name);
    }

    [TestMethod]
    public void ConfirmEvent_MapsNameAndPayload()
    {
        var frame = AgentEventProtocol.ToFrame(new ToolConfirmationRequestedEvent(
            "cid", "DeleteFileAsync", new Dictionary<string, object?> { ["path"] = "a" }, 60));

        Assert.AreEqual("tool.confirm", frame!.Name);
        var payload = AgentEventProtocol.SerializePayload(frame.Payload);
        StringAssert.Contains(payload, "\"confirmationId\":\"cid\"");
        StringAssert.Contains(payload, "\"timeoutSeconds\":60");
        StringAssert.Contains(payload, "\"origin\":null", "主智能体发起的确认无来源");
    }

    [TestMethod]
    public void ConfirmEvent_CarriesOrigin_ForOrchestrationNode()
    {
        var origin = new ToolConfirmationOrigin("build", "coder", "生成构建脚本");
        var frame = AgentEventProtocol.ToFrame(new ToolConfirmationRequestedEvent(
            "cid", "WriteFileAsync", new Dictionary<string, object?>(), 60, origin));

        var payload = AgentEventProtocol.SerializePayload(frame!.Payload);
        StringAssert.Contains(payload, "\"origin\":{\"nodeId\":\"build\",\"role\":\"coder\"");
        StringAssert.Contains(payload, "生成构建脚本");
    }

    [TestMethod]
    public void ConfirmEvent_CarriesNotice_WhenReviewUnknownWithReason()
    {
        var frame = AgentEventProtocol.ToFrame(new ToolConfirmationRequestedEvent(
            "cid", "RunShellAsync", new Dictionary<string, object?> { ["command"] = "python x.py" }, 0,
            null, null, null, new ToolSecurityNotice("审查未能确认脚本行为")));

        var payload = AgentEventProtocol.SerializePayload(frame!.Payload);
        StringAssert.Contains(payload, "\"notice\":{\"reason\":\"审查未能确认脚本行为\"}");
        StringAssert.Contains(payload, "\"alert\":null");
    }

    [TestMethod]
    public void QuestionEvent_CarriesCallId()
    {
        var questions = new List<UserQuestion>
        {
            new("选哪个数据库？", [new UserQuestionOption("PostgreSQL"), new UserQuestionOption("SQLite")])
        };
        var frame = AgentEventProtocol.ToFrame(new UserQuestionRequestedEvent(
            "q-1", questions, 120, null, "call-ask-1"));

        Assert.AreEqual("tool.question", frame!.Name);
        var payload = AgentEventProtocol.SerializePayload(frame.Payload);
        StringAssert.Contains(payload, "\"questionId\":\"q-1\"");
        StringAssert.Contains(payload, "\"callId\":\"call-ask-1\"");
    }

    [TestMethod]
    public void QuestionEvent_CallIdIsNull_WhenNotProvided()
    {
        var frame = AgentEventProtocol.ToFrame(new UserQuestionRequestedEvent("q-1", [], 0));

        var payload = AgentEventProtocol.SerializePayload(frame!.Payload);
        StringAssert.Contains(payload, "\"callId\":null");
    }

    [TestMethod]
    public void AttachmentEvents_MapAddedAndSkipped()
    {
        Assert.AreEqual("attachment.added", AgentEventProtocol.ToFrame(
            new AttachmentAddedEvent("a.png", "image/png", 1, "https://x/a.png"))!.Name);
        Assert.AreEqual("attachment.skipped", AgentEventProtocol.ToFrame(
            new AttachmentSkippedEvent("https://x/b.pdf", "不支持的附件类型"))!.Name);
    }

    [TestMethod]
    public void ErrorEvent_MapsToError()
    {
        Assert.AreEqual("error", AgentEventProtocol.ToFrame(new ErrorEvent("bad"))!.Name);
    }

    [TestMethod]
    public void TodoUpdatedEvent_MapsToTodoUpdated_WithFullSnapshotPayload()
    {
        var snapshot = new TodoSnapshot
        {
            Revision = 3,
            UpdatedAt = 1_750_000_000_000,
            Todos =
            [
                new TodoItem { Id = "t1", Content = "补单元测试", Status = "completed" },
                new TodoItem { Id = "t2", Content = "跑集成测试", Status = "in_progress", ActiveForm = "正在跑集成测试" }
            ]
        };

        var frame = AgentEventProtocol.ToFrame(new TodoUpdatedEvent(snapshot));

        Assert.IsNotNull(frame);
        Assert.AreEqual("todo.updated", frame!.Name);
        var payload = AgentEventProtocol.SerializePayload(frame.Payload);
        StringAssert.Contains(payload, "\"revision\":3");
        StringAssert.Contains(payload, "\"updatedAt\":1750000000000");
        StringAssert.Contains(payload, "\"id\":\"t1\"");
        StringAssert.Contains(payload, "\"id\":\"t2\"");
        StringAssert.Contains(payload, "\"activeForm\":\"正在跑集成测试\"");
    }

    [TestMethod]
    public void OrchestrationProgress_IsIgnored()
    {
        var evt = new OrchestrationProgressEvent(ProgressEventType.PlanningStarted, null, "x", null, null);

        Assert.IsNull(AgentEventProtocol.ToFrame(evt));
    }
}