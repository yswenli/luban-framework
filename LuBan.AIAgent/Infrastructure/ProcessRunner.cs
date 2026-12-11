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
*命名空间：LuBan.AIAgent.Infrastructure
*文件名： ProcessRunner
*版本号： V1.0.0.0
*唯一标识：ac994282-d7e3-43e7-bb44-e1d47c4d34e0
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/7/31
*描述：进程运行器
*
*=================================================
*修改标记
*修改时间：2026/7/31
*修改人： yswenli
*版本号： V1.0.0.0
*描述：进程运行器
*
*****************************************************************************/
namespace LuBan.AIAgent.Infrastructure;

/// <summary>
/// 进程执行器，用于执行外部命令
/// </summary>
public sealed class ProcessRunner
{
    /// <summary>
    /// 异步执行命令
    /// </summary>
    /// <param name="executable">可执行文件</param>
    /// <param name="arguments">命令行参数</param>
    /// <param name="workingDir">工作目录</param>
    /// <param name="stdin">标准输入</param>
    /// <param name="timeoutMs">超时时间（毫秒）</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <param name="argumentList">
    /// 参数列表。非 null 时优先于 <paramref name="arguments"/>，由框架按目标进程的引用规则安全拼接，
    /// 适用于参数本身含空格/引号的场景（如 PowerShell -Command）。
    /// </param>
    /// <param name="outputEncoding">
    /// 标准输出/错误流解码编码。为 null 时使用平台默认（cmd 已通过 chcp 保证 UTF-8，可传 UTF-8）。
    /// </param>
    /// <returns>执行结果</returns>
    public Task<ProcessResult> RunAsync(
        string executable,
        string arguments,
        string? workingDir = null,
        string? stdin = null,
        int timeoutMs = 120000,
        CancellationToken cancellationToken = default,
        IReadOnlyList<string>? argumentList = null,
        Encoding? outputEncoding = null)
        => RunCoreAsync(
            executable, arguments, workingDir, stdin, timeoutMs, cancellationToken, argumentList, outputEncoding, null);

    /// <summary>
    /// 异步执行命令，并为子进程追加 / 覆盖环境变量。
    /// </summary>
    /// <param name="executable">可执行文件</param>
    /// <param name="arguments">命令行参数</param>
    /// <param name="environment">
    /// 追加 / 覆盖到子进程的环境变量（如一次性 Git 凭据所需的 <c>GIT_CONFIG_GLOBAL</c>）。
    /// </param>
    /// <param name="workingDir">工作目录</param>
    /// <param name="stdin">标准输入</param>
    /// <param name="timeoutMs">超时时间（毫秒）</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <param name="argumentList">参数列表（语义同 <see cref="RunAsync"/>）</param>
    /// <param name="outputEncoding">标准输出 / 错误流解码编码</param>
    /// <returns>执行结果</returns>
    public Task<ProcessResult> RunWithEnvironmentAsync(
        string executable,
        string arguments,
        IReadOnlyDictionary<string, string> environment,
        string? workingDir = null,
        string? stdin = null,
        int timeoutMs = 120000,
        CancellationToken cancellationToken = default,
        IReadOnlyList<string>? argumentList = null,
        Encoding? outputEncoding = null)
    {
        ArgumentNullException.ThrowIfNull(environment);
        return RunCoreAsync(
            executable, arguments, workingDir, stdin, timeoutMs, cancellationToken, argumentList, outputEncoding, environment);
    }

    /// <summary>执行命令；<paramref name="environment"/> 非 null 时向子进程追加环境变量。</summary>
    private async Task<ProcessResult> RunCoreAsync(
        string executable,
        string arguments,
        string? workingDir,
        string? stdin,
        int timeoutMs,
        CancellationToken cancellationToken,
        IReadOnlyList<string>? argumentList,
        Encoding? outputEncoding,
        IReadOnlyDictionary<string, string>? environment)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = executable,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            // 始终重定向 stdin：命令行解释器遇到未闭合引号等残缺语法时会转向 stdin 等续行输入，
            // 若继承宿主 stdin（调试器/父进程管道永不 EOF）就会一直挂到超时；立即关闭让它拿到 EOF。
            RedirectStandardInput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = workingDir ?? AppContext.BaseDirectory
        };

        if (argumentList != null)
        {
            foreach (var argument in argumentList)
                startInfo.ArgumentList.Add(argument);
        }
        else
        {
            startInfo.Arguments = arguments;
        }

        if (outputEncoding != null)
        {
            startInfo.StandardOutputEncoding = outputEncoding;
            startInfo.StandardErrorEncoding = outputEncoding;
        }

        if (environment != null)
        {
            foreach (var pair in environment)
                startInfo.Environment[pair.Key] = pair.Value;
        }

        using var process = new Process { StartInfo = startInfo };

        // 输出改为按行异步收集而不是 ReadToEnd：mvn/cmd→java 这类孙进程会继承 stdout 句柄，
        // 进程树被杀后句柄仍可能由孙进程持有，ReadToEnd 会一直等到它自然退出（表现为“卡住十几分钟”）。
        // 按行收集则随时可读，进程退出后最多再等一个收尾窗口就返回已有内容。
        var stdoutBuffer = new System.Text.StringBuilder();
        var stderrBuffer = new System.Text.StringBuilder();
        var bufferLock = new object();
        var stdoutEof = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var stderrEof = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is null)
            {
                stdoutEof.TrySetResult(true);
                return;
            }
            lock (bufferLock) stdoutBuffer.AppendLine(e.Data);
        };
        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is null)
            {
                stderrEof.TrySetResult(true);
                return;
            }
            lock (bufferLock) stderrBuffer.AppendLine(e.Data);
        };

        var startedAt = DateTimeOffset.UtcNow;

        // 进程启动失败（如可执行文件不存在）会抛 Win32Exception，需捕获避免终止 agent 循环
        try
        {
            process.Start();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            Logger.Debug($"进程已启动: {executable} {arguments}");
        }
        catch (Win32Exception ex)
        {
            Logger.Error("进程启动失败：可执行文件不存在或无法启动", ex, executable, arguments);
            return new ProcessResult(
                Executable: executable,
                Arguments: arguments,
                ExitCode: -1,
                StandardOutput: "",
                StandardError: $"可执行文件不存在或无法启动: {executable}（{ex.Message}）",
                DurationMs: 0,
                TimedOut: false);
        }
        catch (Exception ex)
        {
            Logger.Error("进程启动失败", ex, executable, arguments);
            return new ProcessResult(
                Executable: executable,
                Arguments: arguments,
                ExitCode: -1,
                StandardOutput: "",
                StandardError: $"进程启动失败: {ex.Message}",
                DurationMs: 0,
                TimedOut: false);
        }

        try
        {
            try
            {
                if (stdin != null)
                {
                    await process.StandardInput.WriteAsync(stdin);
                }

                // 立即关闭 stdin（含未传 stdin 的场景）：让等待续行输入的子进程马上拿到 EOF 退出，
                // 而不是继承宿主管道（调试器/父进程管道永不 EOF）一直挂到超时。
                process.StandardInput.Close();
            }
            catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException)
            {
                // 子进程已退出或管道已断：stdin 写不进去不影响后续读取输出
            }

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(timeoutMs);

            var timedOut = false;
            try
            {
                await process.WaitForExitAsync(timeoutCts.Token);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                timedOut = true;
                KillProcessTree(process);
                // 回收必须有上限：进程树没杀干净时不能无限等，否则超时形同虚设，
                // 工具会一直挂到外部进程自己退出（历史现象：14 分钟才返回）。
                await WaitExitSafeAsync(process, TimeoutExitGraceMs);
            }
            catch (OperationCanceledException)
            {
                // 用户取消（Esc）：必须杀掉整棵进程树。否则外部进程继续跑到超时，
                // 承载它的会话回合迟迟不返回，串行队列被占住，下一条消息只会静默排队。
                KillProcessTree(process);
                await WaitExitSafeAsync(process, TimeoutExitGraceMs);
                throw;
            }

            // 进程退出后再等输出收尾：正常退出给足窗口，超时/取消场景只留短窗口，
            // 避免孙进程仍持有管道时把调用挂住。
            await WaitStreamsSafeAsync(
                timedOut ? TimedOutStreamFlushMs : NormalStreamFlushMs, stdoutEof.Task, stderrEof.Task);

            string stdout;
            string stderr;
            lock (bufferLock)
            {
                stdout = stdoutBuffer.ToString();
                stderr = stderrBuffer.ToString();
            }
            var completedAt = DateTimeOffset.UtcNow;

            return new ProcessResult(
                Executable: executable,
                Arguments: arguments,
                ExitCode: timedOut ? -1 : process.ExitCode,
                StandardOutput: Normalize(stdout),
                StandardError: Normalize(stderr),
                DurationMs: (int)(completedAt - startedAt).TotalMilliseconds,
                TimedOut: timedOut);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // 取消是"回合被中断"，不是"执行失败"：向上抛出，让宿主按取消收尾
            Logger.Info($"进程已取消并终止: {executable} {arguments}");
            throw;
        }
        catch (Exception ex)
        {
            Logger.Error("进程执行失败", ex, executable, arguments);
            return new ProcessResult(
                Executable: executable,
                Arguments: arguments,
                ExitCode: -1,
                StandardOutput: "",
                StandardError: $"进程执行失败: {ex.Message}",
                DurationMs: 0,
                TimedOut: false);
        }
    }

    /// <summary>被杀进程的退出等待上限：够进程树收尾，又不至于让工具长期挂住。</summary>
    private const int TimeoutExitGraceMs = 5000;

    /// <summary>正常退出后等待输出流收尾的窗口（毫秒）。</summary>
    private const int NormalStreamFlushMs = 2000;

    /// <summary>超时/取消后等待输出流收尾的窗口（毫秒）：只取已收集内容，不为残留孙进程陪等。</summary>
    private const int TimedOutStreamFlushMs = 300;

    private static string Normalize(string value) => value.Replace("\r\n", "\n");

    /// <summary>
    /// 等待进程退出，最多等 <paramref name="timeoutMs"/>；已退出、句柄失效或超时都静默返回。
    /// </summary>
    /// <param name="process">目标进程。</param>
    /// <param name="timeoutMs">等待上限（毫秒）。</param>
    private static async Task WaitExitSafeAsync(Process process, int timeoutMs)
    {
        try
        {
            await process.WaitForExitAsync().WaitAsync(TimeSpan.FromMilliseconds(timeoutMs));
        }
        catch
        {
            // 已退出 / 超时 / 句柄失效：都不影响把已收集的输出返回给调用方
        }
    }

    /// <summary>
    /// 等待输出流读到 EOF，最多等 <paramref name="timeoutMs"/>；孙进程仍持有管道时不再陪等。
    /// </summary>
    /// <param name="timeoutMs">等待上限（毫秒）。</param>
    /// <param name="streams">输出流 EOF 任务。</param>
    private static async Task WaitStreamsSafeAsync(int timeoutMs, params Task[] streams)
    {
        try
        {
            await Task.WhenAll(streams).WaitAsync(TimeSpan.FromMilliseconds(timeoutMs));
        }
        catch
        {
            // 收尾超时：返回已收集到的内容即可
        }
    }

    /// <summary>
    /// 终止进程及其子进程树；进程已退出或无权访问时静默忽略。
    /// </summary>
    /// <param name="process">目标进程。</param>
    private static void KillProcessTree(Process process)
    {
        try
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
        }
        catch
        {
            // 进程已退出 / 无权限：忽略即可，不能因为杀进程失败而吞掉取消语义
        }
    }
}

/// <summary>
/// 进程执行结果
/// </summary>
/// <param name="Executable">可执行文件</param>
/// <param name="Arguments">命令行参数</param>
/// <param name="ExitCode">退出代码</param>
/// <param name="StandardOutput">标准输出</param>
/// <param name="StandardError">标准错误</param>
/// <param name="DurationMs">执行时长（毫秒）</param>
/// <param name="TimedOut">是否超时</param>
public sealed record ProcessResult(
    string Executable,
    string Arguments,
    int ExitCode,
    string StandardOutput,
    string StandardError,
    int DurationMs,
    bool TimedOut);
