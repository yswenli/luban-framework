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
*文件名： BackgroundShellUnitTest
*版本号： V1.0.0.0
*唯一标识：c3d81f57-2a94-4e6b-b0d8-7f5e19c4a283
*当前的用户域：WALLE
*创建人：yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/12/1
*描述：后台 Shell（Bash runInBackground / BashOutput / KillShell）单元测试
*
*****************************************************************************/

using System.Text.Json;

using LuBan.AIAgent.Abstractions;
using LuBan.AIAgent.Abstractions.Models;
using LuBan.AIAgent.Configuration;
using LuBan.AIAgent.Hosting;
using LuBan.AIAgent.Infrastructure;
using LuBan.AIAgent.Tools.Script;

using Microsoft.Extensions.Options;

namespace LuBan.XTestProject;

/// <summary>
/// 后台 Shell 能力测试：启动立即返回、增量读取输出、终止进程、会话上限。
/// </summary>
[TestClass]
public class BackgroundShellUnitTest
{
    private static ShellEnvironmentDetector _detector = null!;
    private static LuaScriptRunner _lua = null!;

    [ClassInitialize]
    public static void ClassInitialize(TestContext _)
    {
        _detector = new ShellEnvironmentDetector();
        _lua = new LuaScriptRunner();
    }

    [ClassCleanup]
    public static void ClassCleanup()
    {
        _lua.Dispose();
    }

    /// <summary>后台命令：先打印一行标记，再保持存活若干秒。</summary>
    private static string LongRunningCommand()
        => _detector.Resolve(string.Empty).Kind switch
        {
            ShellKind.PowerShell => "Write-Output 'bg-ready'; Start-Sleep -Seconds 20",
            ShellKind.Cmd => "echo bg-ready & ping -n 21 127.0.0.1 >NUL",
            _ => "echo bg-ready; sleep 20"
        };

    /// <summary>后台命令：打印一行后以退出码 7 结束。</summary>
    private static string ExitingCommand()
        => _detector.Resolve(string.Empty).Kind switch
        {
            ShellKind.PowerShell => "Write-Output 'bg-done'; exit 7",
            ShellKind.Cmd => "echo bg-done & exit /b 7",
            _ => "echo bg-done; exit 7"
        };

    private static (ScriptToolGroup Group, BackgroundShellRegistry Registry) BuildGroup(
        int perSessionLimit = 8, string? sessionId = null, BackgroundShellRegistry? shared = null)
    {
        var options = new LuBanAgentOptions();
        options.Tools.Script.MaxBackgroundProcesses = perSessionLimit;
        var registry = shared ?? new BackgroundShellRegistry(Options.Create(options));
        var group = new ScriptToolGroup(
            new ScriptToolOptions { Shell = string.Empty, DefaultTimeout = 30000 },
            new ProcessRunner(),
            _lua,
            _detector,
            new ToolConfirmationService(new ToolConfirmationContext { Mode = ToolPermissionMode.BypassPermissions }),
            sessionContext: sessionId is null ? null : new TestSessionScope(sessionId),
            backgroundShells: registry);
        return (group, registry);
    }

    /// <summary>仅提供会话标识与临时目录的会话上下文，用于验证按会话隔离与清理。</summary>
    private sealed class TestSessionScope(string sessionId) : ISessionContext
    {
        public string? SessionId { get; } = sessionId;

        public string EffectiveRoot => Path.GetTempPath();

        public WorktreeSession? ActiveWorktree => null;

        public IReadOnlyList<string> AllowedRoots => [];

        public string ResolveTempDirectory()
            => Path.Combine(Path.GetTempPath(), "luban-bg-shell-test", SessionId!);

        public bool IsWithinEffectiveRoot(string path) => true;
    }

    private static string ReadShellId(ToolResult<string> result)
    {
        Assert.IsTrue(result.IsSuccess, result.Message);
        using var document = JsonDocument.Parse(result.Data!);
        var id = document.RootElement.GetProperty("shellId").GetString();
        Assert.IsFalse(string.IsNullOrWhiteSpace(id), "后台启动结果缺少 shellId");
        return id!;
    }

    private static JsonElement ReadPayload(ToolResult<string> result)
    {
        Assert.IsTrue(result.IsSuccess, result.Message);
        using var document = JsonDocument.Parse(result.Data!);
        return document.RootElement.Clone();
    }

    /// <summary>
    /// 后台启动立即返回句柄；BashOutput 能读到已产生的输出；KillShell 能结束进程。
    /// </summary>
    [TestMethod]
    public async Task RunShellAsync_Background_ReturnsHandleAndStreamsOutput()
    {
        var (group, registry) = BuildGroup();
        try
        {
            var startedAt = DateTimeOffset.UtcNow;
            var started = await group.RunShellAsync(LongRunningCommand(), runInBackground: true);
            var elapsed = DateTimeOffset.UtcNow - startedAt;

            var shellId = ReadShellId(started);
            Assert.IsTrue(elapsed < TimeSpan.FromSeconds(15), $"后台启动不应等待命令结束，实际耗时 {elapsed.TotalSeconds:F1}s");

            // 等待标记输出（服务启动日志通常需要一点时间）
            var output = await group.BashOutputAsync(shellId, waitSeconds: 10);
            var payload = ReadPayload(output);
            Assert.AreEqual("running", payload.GetProperty("status").GetString());
            StringAssert.Contains(payload.GetProperty("stdout").GetString() ?? string.Empty, "bg-ready");

            // 增量语义：第二次读取不应重复上一段
            var again = ReadPayload(await group.BashOutputAsync(shellId));
            Assert.AreEqual(string.Empty, again.GetProperty("stdout").GetString());

            var killed = ReadPayload(await group.KillShellAsync(shellId));
            Assert.IsTrue(killed.GetProperty("killed").GetBoolean(), "KillShell 应真正终止运行中的后台进程");
            Assert.AreEqual("killed", killed.GetProperty("status").GetString());
        }
        finally
        {
            registry.Dispose();
        }
    }

    /// <summary>
    /// 后台进程自行结束：BashOutput 报告 exited 与真实退出码（退出码非 0 不算工具失败）。
    /// </summary>
    [TestMethod]
    public async Task RunShellAsync_Background_ReportsExitCode()
    {
        var (group, registry) = BuildGroup();
        try
        {
            var shellId = ReadShellId(await group.RunShellAsync(ExitingCommand(), runInBackground: true));

            var payload = ReadPayload(await group.BashOutputAsync(shellId, waitSeconds: 10));
            Assert.AreEqual("exited", payload.GetProperty("status").GetString());
            Assert.AreEqual(7, payload.GetProperty("exitCode").GetInt32());
            StringAssert.Contains(payload.GetProperty("stdout").GetString() ?? string.Empty, "bg-done");

            // 已退出的进程再终止：不是失败，只是 killed=false
            var killed = ReadPayload(await group.KillShellAsync(shellId));
            Assert.IsFalse(killed.GetProperty("killed").GetBoolean());
            Assert.AreEqual("exited", killed.GetProperty("status").GetString());
        }
        finally
        {
            registry.Dispose();
        }
    }

    /// <summary>未知 shellId 返回可读失败信息（不抛异常）。</summary>
    [TestMethod]
    public async Task BashOutput_UnknownShell_ReturnsFailure()
    {
        var (group, registry) = BuildGroup();
        try
        {
            var output = await group.BashOutputAsync("sh-not-exists");
            Assert.IsFalse(output.IsSuccess);
            StringAssert.Contains(output.Message ?? string.Empty, "未找到后台进程");
        }
        finally
        {
            registry.Dispose();
        }
    }

    /// <summary>后台命令：分步打进度后以退出码 5 结束（用于验证 untilExit 的累积与一次等到结束）。</summary>
    private static string SteppedExitingCommand()
        => _detector.Resolve(string.Empty).Kind switch
        {
            ShellKind.PowerShell =>
                "1..3 | ForEach-Object { Write-Output ('step-' + $_); Start-Sleep -Milliseconds 250 }; exit 5",
            ShellKind.Cmd => "echo step-1 & ping -n 2 127.0.0.1 >NUL & echo step-2 & echo step-3 & exit /b 5",
            _ => "for i in 1 2 3; do echo step-$i; sleep 0.25; done; exit 5"
        };

    /// <summary>
    /// untilExit=true：一次调用等到进程结束，累积多段输出并给出真实退出码（不产生多次空转轮询）。
    /// </summary>
    [TestMethod]
    public async Task BashOutput_UntilExit_WaitsAndAccumulatesInSingleCall()
    {
        var (group, registry) = BuildGroup();
        try
        {
            var shellId = ReadShellId(await group.RunShellAsync(SteppedExitingCommand(), runInBackground: true));

            var startedAt = DateTimeOffset.UtcNow;
            var payload = ReadPayload(await group.BashOutputAsync(shellId, waitSeconds: 30, untilExit: true));
            var elapsed = DateTimeOffset.UtcNow - startedAt;

            Assert.AreEqual("exited", payload.GetProperty("status").GetString());
            Assert.AreEqual(5, payload.GetProperty("exitCode").GetInt32());

            var stdout = payload.GetProperty("stdout").GetString() ?? string.Empty;
            // 累积语义：untilExit 之前的实现只返回第一段，step-2/step-3 会丢
            StringAssert.Contains(stdout, "step-1");
            StringAssert.Contains(stdout, "step-3");

            Assert.IsTrue(payload.GetProperty("waitedMs").GetInt64() > 0, "结果应带 waitedMs");
            if (_detector.Resolve(string.Empty).Kind == ShellKind.PowerShell)
                Assert.IsTrue(elapsed >= TimeSpan.FromMilliseconds(600), $"应等到进程结束，实际 {elapsed.TotalMilliseconds:F0}ms");
        }
        finally
        {
            registry.Dispose();
        }
    }

    /// <summary>
    /// untilExit=true 但漏传 waitSeconds：按 300 秒等待（不能立刻返回 running，否则又变成空转轮询）。
    /// </summary>
    [TestMethod]
    public async Task BashOutput_UntilExit_WithoutWaitSeconds_StillWaits()
    {
        var (group, registry) = BuildGroup();
        try
        {
            var shellId = ReadShellId(await group.RunShellAsync(SteppedExitingCommand(), runInBackground: true));

            var payload = ReadPayload(await group.BashOutputAsync(shellId, untilExit: true));

            Assert.AreEqual("exited", payload.GetProperty("status").GetString());
            Assert.AreEqual(5, payload.GetProperty("exitCode").GetInt32());
        }
        finally
        {
            registry.Dispose();
        }
    }

    /// <summary>untilExit=false（默认）：一有新输出就返回，保持旧行为不变。</summary>
    [TestMethod]
    public async Task BashOutput_WithoutUntilExit_ReturnsOnFirstOutput()
    {
        var (group, registry) = BuildGroup();
        try
        {
            var shellId = ReadShellId(await group.RunShellAsync(LongRunningCommand(), runInBackground: true));

            var payload = ReadPayload(await group.BashOutputAsync(shellId, waitSeconds: 10));
            Assert.AreEqual("running", payload.GetProperty("status").GetString());
            Assert.IsFalse(payload.GetProperty("untilExit").GetBoolean());

            await group.KillShellAsync(shellId);
        }
        finally
        {
            registry.Dispose();
        }
    }

    /// <summary>进度行折叠：同一行内的 \r 刷新只保留最后一次内容，行数与末尾换行不变。</summary>
    [TestMethod]
    public void CollapseProgressLines_KeepsLastRefreshPerLine()
    {
        Assert.AreEqual("c", ScriptToolGroup.CollapseProgressLines("a\rb\rc"));
        Assert.AreEqual("line1\nline2\n", ScriptToolGroup.CollapseProgressLines("line1\r\nline2\r\n"));
        Assert.AreEqual("下载 100%\n完成", ScriptToolGroup.CollapseProgressLines("下载 10%\r下载 50%\r下载 100%\n完成"));
        Assert.AreEqual(string.Empty, ScriptToolGroup.CollapseProgressLines(null));
        Assert.AreEqual("no-cr", ScriptToolGroup.CollapseProgressLines("no-cr"));
    }

    /// <summary>单会话后台进程数超限时直接报错，不静默排队。</summary>
    [TestMethod]
    public async Task RunShellAsync_Background_RespectsSessionLimit()
    {
        var (group, registry) = BuildGroup(perSessionLimit: 1);
        try
        {
            var first = ReadShellId(await group.RunShellAsync(LongRunningCommand(), runInBackground: true));
            var second = await group.RunShellAsync(LongRunningCommand(), runInBackground: true);

            Assert.IsFalse(second.IsSuccess, "超过单会话上限时应失败");
            StringAssert.Contains(second.Message ?? string.Empty, "上限");

            await group.KillShellAsync(first);
        }
        finally
        {
            registry.Dispose();
        }
    }

    /// <summary>
    /// 后台进程按会话隔离：别的会话拿到 shellId 也读不到输出、杀不掉进程。
    /// </summary>
    [TestMethod]
    public async Task BashOutput_OtherSession_IsRejected()
    {
        var (owner, registry) = BuildGroup(sessionId: "session-owner");
        var (intruder, _) = BuildGroup(sessionId: "session-intruder", shared: registry);
        try
        {
            var shellId = ReadShellId(await owner.RunShellAsync(LongRunningCommand(), runInBackground: true));

            var output = await intruder.BashOutputAsync(shellId);
            Assert.IsFalse(output.IsSuccess, "跨会话读取后台输出应被拒绝");
            StringAssert.Contains(output.Message ?? string.Empty, "未找到后台进程");

            var killed = await intruder.KillShellAsync(shellId);
            Assert.IsFalse(killed.IsSuccess, "跨会话终止后台进程应被拒绝");

            // 归属会话仍能读到该进程，证明上一步没有真的把它杀掉
            var owned = ReadPayload(await owner.BashOutputAsync(shellId));
            Assert.AreEqual("running", owned.GetProperty("status").GetString());

            await owner.KillShellAsync(shellId);
        }
        finally
        {
            registry.Dispose();
        }
    }

    /// <summary>
    /// 会话卸载清理：只终止本会话的后台进程，别的会话不受影响。
    /// </summary>
    [TestMethod]
    public async Task SessionCleanup_KillsOnlyThatSession()
    {
        var (first, registry) = BuildGroup(sessionId: "session-a");
        var (second, _) = BuildGroup(sessionId: "session-b", shared: registry);
        try
        {
            var a = ReadShellId(await first.RunShellAsync(LongRunningCommand(), runInBackground: true));
            var b = ReadShellId(await second.RunShellAsync(LongRunningCommand(), runInBackground: true));

            new BackgroundShellSessionCleanup(registry).Cleanup("session-a");

            Assert.IsNull(registry.Find(a), "卸载会话后其后台进程应从注册表移除");
            Assert.IsNotNull(registry.Find(b), "其它会话的后台进程不应被清理");

            await second.KillShellAsync(b);
        }
        finally
        {
            registry.Dispose();
        }
    }
}