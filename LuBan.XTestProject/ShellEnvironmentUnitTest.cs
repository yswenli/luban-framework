/****************************************************************************
  _           ____                ______                     __          __        _
 | |         |  _ \              |  ____|                    \ \        / /       | |
 | |    _   _| |_) | __ _ _ __   | |__ _ __ __ _ _ __ ___   __\ \  /\  / /__  _ __| | __
 | |   | | | |  _ < / _` | '_ \  |  __| '__/ _` | '_ ` _ \ / _ \ \/  \/ / _ \| '__| |/ /
 | |___| |_| | |_) | (_| | | | |_| |  | | | (_| | | | | | |  __/\  /\  / (_) | |  |   <
 |______\__,_|____/ \__,_|_| |_(_)_|  |_|  \__,_|_| |_| |_|\___| \/  \/ \___/|_|  |_|\_\
*Copyright @ yswenli All Rights Reserved.
*CLR版本： .net10.0
*命名空间：LuBan.XTestProject
*文件名： ShellEnvironmentUnitTest
*版本号： V1.0.0.0
*描述：Shell 环境探测与进程执行：批处理 shim 跳过、stdin 立即 EOF、超时分层
*
*****************************************************************************/

using System.Text;

using LuBan.AIAgent.Abstractions;
using LuBan.AIAgent.Configuration;
using LuBan.AIAgent.Infrastructure;
using LuBan.AIAgent.Tools.Script;

namespace LuBan.XTestProject;

/// <summary>
/// Shell 环境探测与进程执行测试。
/// </summary>
/// <remarks>
/// 覆盖真机故障：PATH 里的 <c>pwsh.cmd</c>（dotnet tool shim）被当成 shell 后，
/// .NET 经 cmd.exe 启动，cmd 二次解析把 <c>-Command</c> 里的引号与 <c>|</c> 拆开，
/// 命令必然失败；残缺语法还会让子进程转向 stdin 等续行输入，继承宿主管道时一直挂到超时。
/// </remarks>
[TestClass]
public class ShellEnvironmentUnitTest
{
    /// <summary>临时 PATH 目录；用完删除。</summary>
    private string _tempPath = null!;

    /// <summary>测试前保存原 PATH（PATH 是进程级全局状态，必须还原）。</summary>
    private string? _originalPath;

    [TestInitialize]
    public void TestInitialize()
    {
        _originalPath = Environment.GetEnvironmentVariable("PATH");
        _tempPath = Path.Combine(Path.GetTempPath(), "luban-shell-env-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(_tempPath);
    }

    [TestCleanup]
    public void TestCleanup()
    {
        Environment.SetEnvironmentVariable("PATH", _originalPath);
        try
        {
            Directory.Delete(_tempPath, recursive: true);
        }
        catch
        {
            // 目录被占用不影响断言结果
        }
    }

    /// <summary>批处理 shim 不能被解析成 shell：.cmd/.bat 一律跳过。</summary>
    [TestMethod]
    public void TestResolveExecutable_SkipsBatchScripts()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Inconclusive("Windows 专属：批处理 shim 只在 Windows 上会经 cmd.exe 中转");
        }

        File.WriteAllText(Path.Combine(_tempPath, "luban-fake-shell.cmd"), "@echo off\r\n");
        File.WriteAllText(Path.Combine(_tempPath, "luban-fake-shell.bat"), "@echo off\r\n");
        Environment.SetEnvironmentVariable("PATH", _tempPath);

        Assert.IsNull(ShellEnvironmentDetector.ResolveExecutable("luban-fake-shell"),
            "只存在 .cmd/.bat 时必须视为不可用，否则命令会被 cmd.exe 二次解析");

        File.WriteAllText(Path.Combine(_tempPath, "luban-fake-shell.exe"), string.Empty);
        var resolved = ShellEnvironmentDetector.ResolveExecutable("luban-fake-shell");

        Assert.IsNotNull(resolved);
        StringAssert.EndsWith(resolved, ".exe");
    }

    /// <summary>显式配置成批处理时回退自动探测，并把原因写进 warning。</summary>
    [TestMethod]
    public void TestDetect_BatchShellConfiguredFallsBack()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Inconclusive("Windows 专属");
        }

        File.WriteAllText(Path.Combine(_tempPath, "luban-fake-shell.cmd"), "@echo off\r\n");
        Environment.SetEnvironmentVariable("PATH", _tempPath);

        var environment = new ShellEnvironmentDetector().Resolve("luban-fake-shell.cmd");

        // PATH 只剩临时目录，自动探测也找不到 shell：这里只断言「没有把 .cmd 当 shell 用」
        Assert.AreNotEqual("luban-fake-shell", environment.Name);
        if (environment.IsAvailable)
        {
            Assert.IsFalse(environment.Executable.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase));
        }
        else
        {
            Assert.IsNotNull(environment.Warning);
            StringAssert.Contains(environment.Warning, "批处理脚本");
        }
    }

    /// <summary>
    /// stdin 必须立即关闭：等待标准输入的子进程要马上拿到 EOF，
    /// 否则继承宿主 stdin（调试器管道）会一直挂到超时。
    /// </summary>
    [TestMethod]
    public async Task TestProcessRunner_ClosesStdinSoChildGetsEof()
    {
        var environment = new ShellEnvironmentDetector().Resolve(string.Empty);
        Assert.IsTrue(environment.IsAvailable, environment.Warning);

        var command = environment.Kind switch
        {
            ShellKind.PowerShell => "[Console]::In.ReadToEnd(); Write-Output 'EOF-OK'",
            ShellKind.Cmd => "set /p x=& echo EOF-OK",
            _ => "cat; echo EOF-OK"
        };
        var built = ShellEnvironmentDetector.BuildCommand(environment, command);

        var result = await new ProcessRunner().RunAsync(
            built.Executable,
            built.Arguments ?? string.Empty,
            workingDir: null,
            stdin: null,
            timeoutMs: 15000,
            cancellationToken: CancellationToken.None,
            argumentList: built.ArgumentList,
            outputEncoding: Encoding.UTF8);

        Assert.IsFalse(result.TimedOut, "子进程等待 stdin 时没有拿到 EOF，仍然挂到超时");
        StringAssert.Contains(result.StandardOutput, "EOF-OK");
    }

    /// <summary>
    /// 引号内的 <c>|</c> 不能被当成管道：这是批处理 shim 故障的最小复现。
    /// </summary>
    [TestMethod]
    public async Task TestShell_QuotedPipeIsNotSplit()
    {
        var environment = new ShellEnvironmentDetector().Resolve(string.Empty);
        Assert.IsTrue(environment.IsAvailable, environment.Warning);

        var command = environment.Kind == ShellKind.Cmd
            ? "echo x|y"
            : "Write-Output \"x|y\"";
        var built = ShellEnvironmentDetector.BuildCommand(environment, command);

        var result = await new ProcessRunner().RunAsync(
            built.Executable,
            built.Arguments ?? string.Empty,
            workingDir: null,
            stdin: null,
            timeoutMs: 15000,
            cancellationToken: CancellationToken.None,
            argumentList: built.ArgumentList,
            outputEncoding: Encoding.UTF8);

        Assert.IsFalse(result.TimedOut, "命令被拆成管道后挂住了");
        Assert.AreEqual(0, result.ExitCode, result.StandardError);
        StringAssert.Contains(result.StandardOutput, "x|y");
    }

    /// <summary>超时分层：长命令用 LongRunningTimeout，显式 timeoutMs 优先，且受 MaxTimeout 约束。</summary>
    [TestMethod]
    public void TestScriptTool_LongRunningCommandUsesLongTimeout()
    {
        var resolver = typeof(ScriptToolGroup).GetMethod("ResolveEffectiveTimeoutMs",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        Assert.IsNotNull(resolver, "ResolveEffectiveTimeoutMs 不存在");

        var context = new ToolConfirmationContext { Mode = ToolPermissionMode.BypassPermissions };
        var confirmation = new ToolConfirmationService(context);
        using var lua = new LuaScriptRunner();
        var group = new ScriptToolGroup(
            new ScriptToolOptions
            {
                Shell = string.Empty,
                DefaultTimeout = 120000,
                LongRunningTimeout = 900000,
                MaxTimeout = 1200000
            },
            new ProcessRunner(),
            lua,
            new ShellEnvironmentDetector(),
            confirmation);

        Assert.AreEqual(900000, (int)resolver.Invoke(group, [null, "npm install"])!, "长命令应放宽到 LongRunningTimeout");
        Assert.AreEqual(120000, (int)resolver.Invoke(group, [null, "Get-ChildItem"])!, "普通命令仍用 DefaultTimeout");
        Assert.AreEqual(3000, (int)resolver.Invoke(group, [3000, "npm install"])!, "显式 timeoutMs 优先");
        Assert.AreEqual(900000, (int)resolver.Invoke(group, [-1, "npm run build"])!, "非正值按未传处理，回落长命令默认值");

        var clamped = new ScriptToolGroup(
            new ScriptToolOptions
            {
                Shell = string.Empty,
                DefaultTimeout = 120000,
                LongRunningTimeout = 900000,
                MaxTimeout = 300000
            },
            new ProcessRunner(),
            lua,
            new ShellEnvironmentDetector(),
            confirmation);

        Assert.AreEqual(300000, (int)resolver.Invoke(clamped, [null, "dotnet build"])!, "长命令默认值也要受 MaxTimeout 约束");
    }
}