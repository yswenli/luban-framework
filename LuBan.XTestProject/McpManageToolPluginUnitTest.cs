/****************************************************************************
*Copyright @ yswenli All Rights Reserved.
*CLR版本：.net10.0
*机器名称：WALLE
*命名空间：LuBan.XTestProject
*文件名：McpManageToolPluginUnitTest
*版本号：V1.0.0.0
*唯一标识：新建
*当前的用户域：WALLE
*创建人：yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/12/30
*描述：校验 MCP 管理工具组对外工具名（AIFunction.Name）——显式短名、不带 Async 后缀，
*      与技能/规则文档和模型 schema 的书写口径一致。
*
*****************************************************************************/

namespace LuBan.XTestProject;

using LuBan.AIAgent.Abstractions;
using LuBan.AIAgent.Configuration;
using LuBan.AIAgent.MCP;
using LuBan.AIAgent.Tools.McpManage;
using Microsoft.Extensions.Options;

[TestClass]
public class McpManageToolPluginUnitTest
{
    [TestMethod]
    public void GetTools_对外工具名不带Async后缀()
    {
        var plugin = new McpManageToolPlugin(Options.Create(new LuBanAgentOptions()));
        var provider = new StubServiceProvider(new Dictionary<Type, object>
        {
            [typeof(MCPRegistry)] = new MCPRegistry(Array.Empty<IMCPClient>()),
            [typeof(IToolConfirmationService)] = Confirm(ConfirmResult.Allow)
        });

        var names = plugin.GetTools(provider.AsDiContainer()).Select(tool => tool.Name).ToArray();

        var expected = new[] { "WriteMcpServer", "DeleteMcpServer", "TestMcpServer" };
        Assert.AreEqual(expected.Length, names.Length, "三个管理工具都应注册");
        Assert.IsTrue(
            expected.All(name => names.Contains(name)) && names.All(name => expected.Contains(name)),
            $"对外名必须是去 Async 的短名，实际为：{string.Join(", ", names)}");
        Assert.IsTrue(
            names.All(name => !name.EndsWith("Async", StringComparison.Ordinal)),
            "对外工具名不得保留 Async 后缀（那是 C# 方法名，属内部实现）");
    }

    private sealed class StubServiceProvider(Dictionary<Type, object> map) : IServiceProvider
    {
        public object? GetService(Type serviceType)
            => map.TryGetValue(serviceType, out var value) ? value : null;
    }

    private static IToolConfirmationService Confirm(ConfirmResult result)
    {
        var context = new ToolConfirmationContext
        {
            Callback = (_, _) => Task.FromResult(result),
            WorkspacePathChecker = _ => true
        };
        return new ToolConfirmationService(context);
    }
}
