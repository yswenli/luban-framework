/****************************************************************************
  _           ____                ______                     __          __        _
 | |         |  _ \              |  ____|                    \ \        / /        | |
 | |     _   | |_) | __ _ _ __   | |__ _ __ __ _ _ __ ___   __\ \  /\  / /__  _ __| | __
 | |    | |  |  _ < / _` | '_ \  |  __| '__/ _` | '_ ` _ \ / _ \ \/  \/ / _ \| '__| |/ /
 | |____| |__| |_) | (_| | | | |_| |  | | | (_| | | | | | |  __/\  /\  / (_) | |  |   <
 |______\____/____/ \__,_|_| |_(_)_|  |_|  \__,_|_| |_| |_|\___| \/  \/ \___/|_|  |_|\_\

*Copyright @ yswenli All Rights Reserved.
*CLR版本： .net10.0
*机器名称：WALLE
*命名空间：LuBan.XTestProject
*文件名： WorkspaceDescriptorUnitTest
*描述：工作区描述只读标记的单元测试
*
*****************************************************************************/

using LuBan.AIAgent.Hosting;

namespace LuBan.XTestProject;

[TestClass]
public class WorkspaceDescriptorUnitTest
{
    [TestMethod]
    public void ReadOnly_默认false_可显式置true()
    {
        var normal = new WorkspaceDescriptor("w", "W", @"C:\w", "LlmWiki");
        Assert.IsFalse(normal.ReadOnly);

        var readOnly = normal with { ReadOnly = true };
        Assert.IsTrue(readOnly.ReadOnly);
    }
}