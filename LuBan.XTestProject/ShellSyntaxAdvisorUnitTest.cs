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
*文件名： ShellSyntaxAdvisorUnitTest
*版本号： V1.0.0.0
*唯一标识：c2b9f4e1-7a35-4d62-8e0f-3b1c5a9d7e26
*当前的用户域：WALLE
*创建人：yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/12/1
*描述：Shell 语法差异诊断单元测试
*
*****************************************************************************/

using System.Text.Json;

using LuBan.AIAgent.Abstractions;
using LuBan.AIAgent.Configuration;
using LuBan.AIAgent.Infrastructure;
using LuBan.AIAgent.Tools.Script;

namespace LuBan.XTestProject;

/// <summary>
/// Shell 语法差异诊断：bash 写法在 pwsh/cmd 下失败时应给出可执行的等价改写提示。
/// </summary>
[TestClass]
public class ShellSyntaxAdvisorUnitTest
{
    private static ShellEnvironment Env(ShellKind kind, string name)
        => new(kind, name + ".exe", name, "Windows", true, null);

    /// <summary>
    /// bash 环境：即使命中 export 也不提示（本来就该用 bash 语法）。
    /// </summary>
    [TestMethod]
    public void Analyze_BashEnvironment_NoHint()
    {
        var advice = ShellSyntaxAdvisor.Analyze(
            Env(ShellKind.Bash, "bash"), "export FOO=bar", 1, "command not found");

        Assert.IsFalse(advice.HasHints);
        Assert.IsNull(advice.Message);
    }

    /// <summary>
    /// PowerShell：export 应给出 $env: 等价写法。
    /// </summary>
    [TestMethod]
    public void Analyze_PowerShell_Export_ReturnsHint()
    {
        var advice = ShellSyntaxAdvisor.Analyze(
            Env(ShellKind.PowerShell, "pwsh"), "export FOO=bar", 1, "export: not recognized");

        Assert.IsTrue(advice.HasHints);
        Assert.IsNotNull(advice.Message);
        var hint = advice.Hints.Single(h => h.Fragment.Contains("export"));
        StringAssert.Contains(hint.Suggestion, "$env:FOO='bar'");
        StringAssert.Contains(hint.Reason, "pwsh");
    }

    /// <summary>
    /// PowerShell：/dev/null 应改写为 $null。
    /// </summary>
    [TestMethod]
    public void Analyze_PowerShell_DevNull_ReturnsHint()
    {
        var advice = ShellSyntaxAdvisor.Analyze(
            Env(ShellKind.PowerShell, "pwsh"), "echo hi > /dev/null", 1, null);

        Assert.IsTrue(advice.HasHints);
        Assert.AreEqual("$null", advice.Hints.Single().Suggestion);
    }

    /// <summary>
    /// PowerShell：rm -rf 应改写为 Remove-Item -Recurse -Force。
    /// </summary>
    [TestMethod]
    public void Analyze_PowerShell_RemoveRecursive_ReturnsHint()
    {
        var advice = ShellSyntaxAdvisor.Analyze(
            Env(ShellKind.PowerShell, "pwsh"), "rm -rf bin", 1, null);

        Assert.IsTrue(advice.HasHints);
        StringAssert.Contains(advice.Hints.Single().Suggestion, "Remove-Item -Recurse -Force");
    }

    /// <summary>
    /// PowerShell：ls -la 的 bash 参数应改写为 Get-ChildItem -Force。
    /// </summary>
    [TestMethod]
    public void Analyze_PowerShell_LsBashFlags_ReturnsHint()
    {
        var advice = ShellSyntaxAdvisor.Analyze(
            Env(ShellKind.PowerShell, "pwsh"), "ls -la", 1, null);

        Assert.IsTrue(advice.HasHints);
        StringAssert.Contains(advice.Hints.Single().Suggestion, "Get-ChildItem -Force");
    }

    /// <summary>
    /// cmd：cat 应改写为 type（PowerShell 下有 cat 别名，不应提示）。
    /// </summary>
    [TestMethod]
    public void Analyze_Cmd_Cat_ReturnsHint()
    {
        var cmdAdvice = ShellSyntaxAdvisor.Analyze(
            Env(ShellKind.Cmd, "cmd"), "cat a.txt", 1, null);
        Assert.IsTrue(cmdAdvice.HasHints);
        StringAssert.Contains(cmdAdvice.Hints.Single().Suggestion, "type");

        var pwshAdvice = ShellSyntaxAdvisor.Analyze(
            Env(ShellKind.PowerShell, "pwsh"), "cat a.txt", 1, null);
        Assert.IsFalse(pwshAdvice.Hints.Any(h => h.Fragment.Contains("cat")),
            "PowerShell 下 cat 是 Get-Content 别名，不应被判定为语法不兼容");
    }

    /// <summary>
    /// PowerShell 5.1 不支持 && / ||，pwsh 7 支持：只对 powershell 5.1 提示。
    /// </summary>
    [TestMethod]
    public void Analyze_LogicalOperators_OnlyForWindowsPowerShell()
    {
        var ps5 = ShellSyntaxAdvisor.Analyze(
            Env(ShellKind.PowerShell, "powershell"), "dotnet build && dotnet test", 1, null);
        Assert.IsTrue(ps5.HasHints);

        var pwsh7 = ShellSyntaxAdvisor.Analyze(
            Env(ShellKind.PowerShell, "pwsh"), "dotnet build && dotnet test", 1, null);
        Assert.IsFalse(pwsh7.HasHints);
    }

    /// <summary>
    /// 失败但与 shell 语法无关：不给提示，避免对普通构建失败产生误导。
    /// </summary>
    [TestMethod]
    public void Analyze_UnrelatedFailure_NoHint()
    {
        var advice = ShellSyntaxAdvisor.Analyze(
            Env(ShellKind.PowerShell, "pwsh"), "dotnet build", 1, "error CS1002: 应输入 ;");

        Assert.IsFalse(advice.HasHints);
        Assert.IsNull(advice.Message);
    }

    /// <summary>
    /// 失败且 stderr 显示解释器无法解析：未命中具体规则时也给通用纠正提示。
    /// </summary>
    [TestMethod]
    public void Analyze_ParseError_GenericMessage()
    {
        var advice = ShellSyntaxAdvisor.Analyze(
            Env(ShellKind.PowerShell, "pwsh"),
            "some-unknown-thing --x",
            1,
            "ParserError: UnexpectedToken");

        Assert.IsFalse(advice.HasHints);
        Assert.IsNotNull(advice.Message);
        StringAssert.Contains(advice.Message, "pwsh");
    }

    /// <summary>
    /// 退出码为 0 或超时结束：不做语法诊断。
    /// </summary>
    [TestMethod]
    public void Analyze_SuccessOrTimeout_NoHint()
    {
        var env = Env(ShellKind.PowerShell, "pwsh");

        Assert.IsFalse(ShellSyntaxAdvisor.Analyze(env, "export FOO=bar", 0, null).HasHints);
        Assert.IsFalse(ShellSyntaxAdvisor.Analyze(env, "export FOO=bar", -1, null, timedOut: true).HasHints);
    }

    /// <summary>
    /// 端到端：真实执行一条 bash 专属命令，结果 JSON 必须带 syntaxHint 且 Message 给出改写要求。
    /// 仅在非 bash 解释器（Windows 等）下有意义，bash 环境跳过。
    /// </summary>
    [TestMethod]
    public async Task RunShellAsync_BashSyntaxFailure_ReturnsSyntaxHint()
    {
        var detector = new ShellEnvironmentDetector();
        var environment = detector.Resolve(string.Empty);
        if (environment.Kind == ShellKind.Bash || !environment.IsAvailable)
        {
            Assert.Inconclusive("当前环境实际使用 bash，无需语法差异纠正");
            return;
        }

        var context = new ToolConfirmationContext { Mode = ToolPermissionMode.BypassPermissions };
        var confirmation = new ToolConfirmationService(context);
        using var lua = new LuaScriptRunner();
        var group = new ScriptToolGroup(
            new ScriptToolOptions { Shell = string.Empty, DefaultTimeout = 30000 },
            new ProcessRunner(),
            lua,
            detector,
            confirmation);

        var result = await group.RunShellAsync("export LUBAN_SHELL_TEST=1");

        Assert.IsNotNull(result.Data);
        StringAssert.Contains(result.Message ?? string.Empty, "不兼容");

        using var doc = JsonDocument.Parse(result.Data!);
        var root = doc.RootElement;
        Assert.AreNotEqual(0, root.GetProperty("exitCode").GetInt32());
        Assert.IsTrue(root.TryGetProperty("syntaxHint", out var hints));
        Assert.AreEqual(JsonValueKind.Array, hints.ValueKind);
        Assert.IsTrue(hints.GetArrayLength() > 0);
        StringAssert.Contains(hints[0].GetProperty("suggestion").GetString()!, "$env:");
    }
}