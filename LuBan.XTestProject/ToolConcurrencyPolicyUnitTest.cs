/****************************************************************************
  _           ____                ______                     __          __        _
 | |         |  _ \              |  ____|                    \ \        / /       | |
 | |    _   _| |_) | __ _ _ __   | |__ _ __ __ _ _ __ ___   __\ \  /\  / /__ _ __| | __
 | |   | | | |  _ < / _` | '_ \  |  __| '__/ _` | '_ ` _ \ / _ \ \/  \/ / _ \| '__| |/ /
 | |___| |_| | |_) | (_| | | | |_| |  | | | (_| | | | | | |  __/\  /\  / (_) | |  |   <
 |______\__,_|____/ \__,_|_| |_(_)_|  |_|  \__,_|_| |_| |_|\___| \/  \/ \___/|_|  |_|\_\
*Copyright @ yswenli All Rights Reserved.
*CLR版本： .net10.0
*命名空间：LuBan.XTestProject
*文件名： ToolConcurrencyPolicyUnitTest
*版本号： V1.0.0.0
*唯一标识：新建
*当前的用户域：WALLE
*创建人：yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/12/18
*描述：工具并发策略必须覆盖所有「动磁盘」的工具名，漏一个就会与并发写入抢同一文件
*
*****************************************************************************/

using LuBan.AIAgent.Hosting;

namespace LuBan.XTestProject;

[TestClass]
public class ToolConcurrencyPolicyUnitTest
{
    /// <summary>
    /// 文件类工具必须串行；新增文件/脚本工具时若忘了登记，同轮并发就会撞同一份磁盘内容。
    /// </summary>
    [TestMethod]
    public void RequiresSerialization_FileSystemTools_ReturnsTrue()
    {
        foreach (var name in new[]
                 {
                     "Read", "ReadSpreadsheet", "Write", "Edit", "MultiEdit", "BatchEdit",
                     "LS", "Glob", "Grep", "GetWorkspaceOverview",
                     "DeleteFile", "DeleteDirectory", "CreateDirectory",
                     "CopyFile", "MoveFile", "GetFileInfo",
                     "Bash", "BashOutput", "KillShell", "RunLua", "RunPython",
                     "GitCommit", "GitStatus", "EnterWorktree", "FinishWorktree", "AbandonWorktree", "WorktreeStatus"
                 })
        {
            Assert.IsTrue(ToolConcurrencyPolicy.RequiresSerialization(name), $"未纳入串行：{name}");
        }
    }

    /// <summary>与磁盘无关的工具不应被串行，否则白白牺牲并发。</summary>
    [TestMethod]
    public void RequiresSerialization_NonFileTools_ReturnsFalse()
    {
        foreach (var name in new[] { "TaskSubAgent", "TodoWrite", "WebFetch", "Skill", "AskUserQuestion", "MemorySave", null, "" })
        {
            Assert.IsFalse(ToolConcurrencyPolicy.RequiresSerialization(name), $"{name} 不应被串行");
        }
    }
}