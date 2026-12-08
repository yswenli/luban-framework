/****************************************************************************
  _           ____                ______                     __          __        _
 | |         |  _ \              |  ____|                    \ \        / /       | |
 | |    _   _| |_) | __ _ _ __   | |__| |__ _ __ _ __ ___   __\ \  /\  / /__  _ __| | __
 | |   | | | |  _ < / _` | '_ \  |  __|  __/ _` | '_ ` _ \ / _ \ \/  \/ / _ \| '__| |/ /
 | |___| |_| | |_) | (_| | | | |_| |  | | | (_| | | | | | |  __/\  /\  / (_) | |  |   <
 |______\__,_|____/ \__,_|_| |_(_)_|  |_|  \__,_|_| |_| |_|\___| \/  \/ \___/|_|  |_|\_\
*Copyright @ yswenli All Rights Reserved.
*CLR版本： .net10.0
*命名空间：LuBan.XTestProject
*文件名： TurnMetricsOutcomeUnitTest
*描述：工具调用结果状态采集（落库后可统计失败率）
*
*****************************************************************************/

using System.Text.Json;

using LuBan.AIAgent.Abstractions;
using LuBan.AIAgent.Hosting;

namespace LuBan.XTestProject;

/// <summary>
/// 回合指标里的工具结果状态，以及工具结果失败/计划项的判定。
/// </summary>
[TestClass]
public class TurnMetricsOutcomeUnitTest
{
    /// <summary>成功不带错误；失败原因按上限截断；新一轮清空上一轮记录。</summary>
    [TestMethod]
    public void RecordToolOutcome_StoresStatusAndTruncatesError()
    {
        var metrics = new TurnMetrics();
        metrics.BeginTurn();

        metrics.RecordToolOutcome("call-ok", TurnMetrics.ToolStatusDone);
        metrics.RecordToolOutcome("call-bad", TurnMetrics.ToolStatusFailed, new string('错', 500));
        metrics.RecordToolOutcome("call-stop", TurnMetrics.ToolStatusCancelled, "工具执行已被用户停止");

        Assert.AreEqual(TurnMetrics.ToolStatusDone, metrics.GetToolOutcome("call-ok")!.Status);
        Assert.IsNull(metrics.GetToolOutcome("call-ok")!.Error, "成功不应带错误信息");

        var failed = metrics.GetToolOutcome("call-bad")!;
        Assert.AreEqual(TurnMetrics.ToolStatusFailed, failed.Status);
        Assert.IsTrue(failed.Error!.Length <= 201, "失败原因应截断到 200 字以内");
        StringAssert.EndsWith(failed.Error, "…");

        Assert.AreEqual(TurnMetrics.ToolStatusCancelled, metrics.GetToolOutcome("call-stop")!.Status);

        metrics.BeginTurn();
        Assert.IsNull(metrics.GetToolOutcome("call-bad"), "开始新一轮应清空上一轮结果");
    }

    /// <summary>未登记的状态按成功处理（避免脏值让统计口径漂移）。</summary>
    [TestMethod]
    public void RecordToolOutcome_UnknownStatus_FallsBackToDone()
    {
        var metrics = new TurnMetrics();
        metrics.BeginTurn();
        metrics.RecordToolOutcome("call-x", "whatever", "err");

        var outcome = metrics.GetToolOutcome("call-x")!;
        Assert.AreEqual(TurnMetrics.ToolStatusDone, outcome.Status);
        Assert.IsNull(outcome.Error);
    }

    /// <summary>业务失败（ToolResult.Fail）要能被识别，且兼容 AIFunctionFactory 序列化后的 JsonElement。</summary>
    [TestMethod]
    public void IsFailure_HandlesObjectAndJsonElement()
    {
        var fail = ToolResult.Fail<string>("未找到匹配内容");
        Assert.IsTrue(ToolResult.IsFailure(fail, out var message));
        Assert.AreEqual("未找到匹配内容", message);

        using var doc = JsonDocument.Parse("""{"isSuccess":false,"message":"路径不存在"}""");
        Assert.IsTrue(ToolResult.IsFailure(doc.RootElement, out var jsonMessage));
        Assert.AreEqual("路径不存在", jsonMessage);

        var ok = ToolResult.Ok<string>("fine");
        Assert.IsFalse(ToolResult.IsFailure(ok, out _));

        using var okDoc = JsonDocument.Parse("""{"isSuccess":true,"message":null}""");
        Assert.IsFalse(ToolResult.IsFailure(okDoc.RootElement, out _));
    }

    /// <summary>Plan 模式只记录计划项，不算失败。</summary>
    [TestMethod]
    public void IsPlanned_RecognizesPlanResult()
    {
        var planned = ToolResult.Plan<string>();
        Assert.IsTrue(ToolResult.IsPlanned(planned));
        Assert.IsFalse(ToolResult.IsPlanned(ToolResult.Fail<string>("x")));
    }
}