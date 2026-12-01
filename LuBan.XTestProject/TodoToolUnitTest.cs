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
*描述：验证 TodoWrite 的覆盖式写入、状态归一与参数校验
*
*****************************************************************************/
using LuBan.AIAgent.Tools.Todo;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace LuBan.XTestProject;

[TestClass]
public class TodoToolUnitTest
{
    [TestMethod]
    public void TodoWriteAsync_RendersItemsAndCountsCompleted()
    {
        var group = new TodoToolGroup();

        var result = group.TodoWriteAsync(
        [
            new TodoItem { Content = "补单元测试", Status = "completed" },
            new TodoItem { Content = "补文档", Status = "pending" },
        ]);

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual("待办已更新：1/2 已完成", result.Message);
        StringAssert.Contains(result.Data, "待办清单（1/2 已完成）");
        StringAssert.Contains(result.Data, "- [x] 补单元测试");
        StringAssert.Contains(result.Data, "- [ ] 补文档");
    }

    [TestMethod]
    public void TodoWriteAsync_InProgressItemShowsActiveForm()
    {
        var group = new TodoToolGroup();

        var result = group.TodoWriteAsync(
        [
            new TodoItem { Content = "补单元测试", Status = "in_progress", ActiveForm = "正在补单元测试" },
        ]);

        Assert.IsTrue(result.IsSuccess);
        StringAssert.Contains(result.Data, "- [~] 补单元测试（正在补单元测试）");
    }

    [TestMethod]
    public void TodoWriteAsync_EmptyList_ClearsList()
    {
        var group = new TodoToolGroup();

        var result = group.TodoWriteAsync([]);

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual("待办清单已清空", result.Message);
        StringAssert.Contains(result.Data, "待办清单已清空");
    }

    [TestMethod]
    public void TodoWriteAsync_UnknownStatus_FallsBackToPendingAndWarns()
    {
        var group = new TodoToolGroup();

        var result = group.TodoWriteAsync(
        [
            new TodoItem { Content = "补文档", Status = "blocked" },
        ]);

        Assert.IsTrue(result.IsSuccess);
        StringAssert.Contains(result.Data, "- [ ] 补文档");
        StringAssert.Contains(result.Data, "blocked");
    }

    [TestMethod]
    public void TodoWriteAsync_EmptyContent_Fails()
    {
        var group = new TodoToolGroup();

        var result = group.TodoWriteAsync(
        [
            new TodoItem { Content = "  ", Status = "pending" },
        ]);

        Assert.IsFalse(result.IsSuccess);
        StringAssert.Contains(result.Message, "待办内容不能为空");
    }
}