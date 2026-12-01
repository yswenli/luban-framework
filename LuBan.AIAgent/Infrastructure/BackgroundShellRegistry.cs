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
*文件名： BackgroundShellRegistry
*版本号： V1.0.0.0
*唯一标识：4f9a6c2e-8b71-4d05-a3e8-5c1f7b9d2460
*当前的用户域：WALLE
*创建人：yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/12/1
*描述：后台 Shell 进程注册表：启动、读取增量输出、终止，并随宿主退出统一清理
*
*****************************************************************************/

namespace LuBan.AIAgent.Infrastructure;

using System.Diagnostics;
using System.Text;

/// <summary>
/// 后台 Shell 进程状态。
/// </summary>
public enum BackgroundShellStatus
{
    /// <summary>仍在运行。</summary>
    Running,

    /// <summary>已自行退出（正常结束或异常退出）。</summary>
    Exited,

    /// <summary>已被 <c>KillShell</c> 或宿主退出终止。</summary>
    Killed
}

/// <summary>
/// 启动后台 Shell 的参数。
/// </summary>
/// <param name="SessionKey">会话键：用于按会话隔离与计数（宿主传入 <c>ISessionContext.SessionId</c>）。</param>
/// <param name="Command">原始命令文本（用于回显与日志，不参与执行）。</param>
/// <param name="Executable">可执行文件路径。</param>
/// <param name="ArgumentList">参数列表；非 null 时优先于 <paramref name="Arguments"/>。</param>
/// <param name="Arguments">原始参数字符串；<paramref name="ArgumentList"/> 为 null 时使用。</param>
/// <param name="WorkingDirectory">工作目录；为空时用宿主进程目录。</param>
/// <param name="Environment">追加/覆盖的环境变量。</param>
/// <param name="OutputEncoding">标准输出/错误流解码编码。</param>
/// <param name="LogDirectory">输出落盘目录；为空时只保留内存缓冲。</param>
public sealed record BackgroundShellStartRequest(
    string SessionKey,
    string Command,
    string Executable,
    IReadOnlyList<string>? ArgumentList = null,
    string? Arguments = null,
    string? WorkingDirectory = null,
    IReadOnlyDictionary<string, string>? Environment = null,
    Encoding? OutputEncoding = null,
    string? LogDirectory = null);

/// <summary>
/// 后台 Shell 自上次读取以来的新增输出。
/// </summary>
/// <param name="Stdout">新增标准输出。</param>
/// <param name="Stderr">新增标准错误。</param>
/// <param name="Truncated">是否有输出因超出缓冲上限而被丢弃（丢弃部分仍写在日志文件中）。</param>
public sealed record BackgroundShellOutput(string Stdout, string Stderr, bool Truncated);

/// <summary>
/// 后台 Shell 句柄。
/// <para>
/// 进程生命周期与单次工具调用解耦：工具返回后进程继续运行，直到 <see cref="Kill"/>、
/// 自身退出，或宿主退出（<see cref="BackgroundShellRegistry.Dispose"/>）时统一清理。
/// </para>
/// </summary>
public sealed class BackgroundShell : IDisposable
{
    private readonly Process _process;
    private readonly ShellOutputBuffer _stdout;
    private readonly ShellOutputBuffer _stderr;
    private readonly Task _stdoutPump;
    private readonly Task _stderrPump;
    private int _killed;
    private bool _disposed;

    internal BackgroundShell(
        string id,
        string sessionKey,
        string command,
        string? workingDirectory,
        Process process,
        ShellOutputBuffer stdout,
        ShellOutputBuffer stderr,
        Task stdoutPump,
        Task stderrPump)
    {
        Id = id;
        SessionKey = sessionKey;
        Command = command;
        WorkingDirectory = workingDirectory;
        _process = process;
        _stdout = stdout;
        _stderr = stderr;
        _stdoutPump = stdoutPump;
        _stderrPump = stderrPump;
        StartedAt = DateTimeOffset.UtcNow;
        Pid = process.Id;
    }

    /// <summary>后台进程标识（<c>BashOutput</c>/<c>KillShell</c> 的入参）。</summary>
    public string Id { get; }

    /// <summary>所属会话键。</summary>
    public string SessionKey { get; }

    /// <summary>原始命令文本。</summary>
    public string Command { get; }

    /// <summary>工作目录。</summary>
    public string? WorkingDirectory { get; }

    /// <summary>进程 ID。</summary>
    public int Pid { get; }

    /// <summary>启动时刻（UTC）。</summary>
    public DateTimeOffset StartedAt { get; }

    /// <summary>标准输出日志文件路径；未落盘时为 null。</summary>
    public string? StdoutLogPath => _stdout.FilePath;

    /// <summary>标准错误日志文件路径；未落盘时为 null。</summary>
    public string? StderrLogPath => _stderr.FilePath;

    /// <summary>当前状态。</summary>
    public BackgroundShellStatus Status
    {
        get
        {
            if (Volatile.Read(ref _killed) == 1) return BackgroundShellStatus.Killed;
            return HasExited ? BackgroundShellStatus.Exited : BackgroundShellStatus.Running;
        }
    }

    /// <summary>进程退出码；仍在运行时为 null。</summary>
    public int? ExitCode
    {
        get
        {
            try
            {
                return _process.HasExited ? _process.ExitCode : null;
            }
            catch
            {
                return null;
            }
        }
    }

    /// <summary>读取自上次调用以来的新增输出。</summary>
    /// <returns>新增输出与截断标记；无新增时两个流均为空串。</returns>
    public BackgroundShellOutput ReadNewOutput()
    {
        var stdout = _stdout.ReadNew();
        var stderr = _stderr.ReadNew();
        return new BackgroundShellOutput(stdout.Text, stderr.Text, stdout.Truncated || stderr.Truncated);
    }

    /// <summary>
    /// 终止进程及其子进程树。
    /// </summary>
    /// <returns>确实发出了终止请求返回 true；进程已退出或无法访问返回 false。</returns>
    public bool Kill()
    {
        if (Volatile.Read(ref _killed) == 1) return false;
        if (HasExited) return false;

        try
        {
            _process.Kill(entireProcessTree: true);
            Volatile.Write(ref _killed, 1);
            return true;
        }
        catch
        {
            // 已退出 / 无权限：不改状态，保持「实际状态以进程为准」
            return false;
        }
    }

    /// <summary>等待两个输出泵把已产生的输出读完（进程退出后用于取回最后一段输出）。</summary>
    internal async Task DrainAsync(TimeSpan timeout)
    {
        try
        {
            await Task.WhenAny(Task.WhenAll(_stdoutPump, _stderrPump), Task.Delay(timeout))
                .ConfigureAwait(false);
        }
        catch
        {
            // 输出泵异常不影响退出状态读取
        }
    }

    private bool HasExited
    {
        get
        {
            try
            {
                return _process.HasExited;
            }
            catch
            {
                return true;
            }
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        Kill();
        try
        {
            if (!_process.HasExited)
            {
                // 给终止留一点时间，避免管道未关闭导致读取线程长期挂起
                _process.WaitForExit(2000);
            }
        }
        catch
        {
            // 忽略
        }

        try { _process.Dispose(); } catch { }
        _stdout.Dispose();
        _stderr.Dispose();
    }
}

/// <summary>
/// 后台 Shell 输出缓冲：内存环形缓冲（保留末尾 N 字符）+ 可选落盘。
/// </summary>
internal sealed class ShellOutputBuffer : IDisposable
{
    private readonly object _gate = new();
    private readonly StringBuilder _buffer = new();
    private readonly int _limit;
    private readonly FileStream? _file;
    private long _total;
    private long _consumed;

    public ShellOutputBuffer(int limitChars, string? filePath)
    {
        _limit = Math.Max(4096, limitChars);

        if (string.IsNullOrWhiteSpace(filePath)) return;

        try
        {
            var directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrWhiteSpace(directory)) Directory.CreateDirectory(directory);
            _file = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.ReadWrite);
            FilePath = filePath;
        }
        catch
        {
            // 落盘失败不影响内存缓冲可用性
            _file = null;
        }
    }

    /// <summary>落盘路径；未落盘时为 null。</summary>
    public string? FilePath { get; }

    /// <summary>追加一段输出。</summary>
    public void Append(string text)
    {
        if (string.IsNullOrEmpty(text)) return;

        lock (_gate)
        {
            _buffer.Append(text);
            _total += text.Length;

            // 超过两倍上限才裁剪，避免每追加一次就搬移整块内存
            if (_buffer.Length > _limit * 2)
            {
                _buffer.Remove(0, _buffer.Length - _limit);
            }

            if (_file is null) return;

            try
            {
                var bytes = Encoding.UTF8.GetBytes(text);
                _file.Write(bytes, 0, bytes.Length);
                _file.Flush();
            }
            catch
            {
                // 落盘异常不影响内存缓冲
            }
        }
    }

    /// <summary>读取自上次读取以来的新增内容。</summary>
    public (string Text, bool Truncated) ReadNew()
    {
        lock (_gate)
        {
            var bufferStart = _total - _buffer.Length;
            var from = _consumed;
            var truncated = false;

            // 读取位置已被裁剪：只能从缓冲区起点开始给
            if (from < bufferStart)
            {
                from = bufferStart;
                truncated = true;
            }

            if (from >= _total)
            {
                _consumed = _total;
                return (string.Empty, truncated);
            }

            var offset = (int)(from - bufferStart);
            var text = _buffer.ToString(offset, _buffer.Length - offset);
            _consumed = _total;
            return (text, truncated);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lock (_gate)
        {
            try { _file?.Dispose(); } catch { }
        }
    }
}

/// <summary>
/// 后台 Shell 进程注册表（进程级单例）。
/// <para>
/// 供 <c>Bash</c> 工具的 <c>runInBackground</c> 使用：启动后立即返回 <see cref="BackgroundShell.Id"/>，
/// 之后由 <c>BashOutput</c> 读取增量输出、<c>KillShell</c> 终止。进程不随回合或工具取消而终止，
/// 只有显式终止、自身退出或宿主退出时清理——长驻服务（如本地 HTTP 服务）因此可跨多轮存活。
/// </para>
/// </summary>
public sealed class BackgroundShellRegistry : IDisposable
{
    /// <summary>最多保留的句柄数（含已退出的，便于事后读取最后输出）。</summary>
    private const int MaxTrackedShells = 128;

    private readonly object _gate = new();
    private readonly Dictionary<string, BackgroundShell> _shells = new(StringComparer.Ordinal);
    private readonly IOptions<LuBanAgentOptions> _options;
    private bool _disposed;

    /// <summary>创建后台 Shell 注册表。</summary>
    /// <param name="options">框架配置（读取 <c>Tools:Script</c> 下的后台进程上限与输出上限）。</param>
    public BackgroundShellRegistry(IOptions<LuBanAgentOptions> options)
    {
        _options = options;
    }

    /// <summary>
    /// 启动后台进程。
    /// </summary>
    /// <param name="request">启动参数。</param>
    /// <returns>后台进程句柄。</returns>
    /// <exception cref="InvalidOperationException">
    /// 宿主正在退出、单会话/进程总量超限，或进程无法启动时抛出（消息可直接回传给模型）。
    /// </exception>
    public BackgroundShell Start(BackgroundShellStartRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var scriptOptions = _options.Value.Tools.Script;
        var id = "sh-" + Guid.NewGuid().ToString("N")[..8];

        lock (_gate)
        {
            if (_disposed)
            {
                throw new InvalidOperationException("宿主正在退出，无法启动后台进程。");
            }

            TrimLocked();

            var running = 0;
            var sessionRunning = 0;
            foreach (var existing in _shells.Values)
            {
                if (existing.Status != BackgroundShellStatus.Running) continue;
                running++;
                if (string.Equals(existing.SessionKey, request.SessionKey, StringComparison.Ordinal)) sessionRunning++;
            }

            if (running >= Math.Max(1, scriptOptions.MaxBackgroundProcessesPerHost))
            {
                throw new InvalidOperationException(
                    $"后台进程数已达宿主上限（{scriptOptions.MaxBackgroundProcessesPerHost}），请先用 KillShell 结束不用的进程。");
            }

            if (sessionRunning >= Math.Max(1, scriptOptions.MaxBackgroundProcesses))
            {
                throw new InvalidOperationException(
                    $"当前会话的后台进程数已达上限（{scriptOptions.MaxBackgroundProcesses}），请先用 KillShell 结束不用的进程。");
            }

            var startInfo = new ProcessStartInfo
            {
                FileName = request.Executable,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                RedirectStandardInput = false,
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = request.WorkingDirectory ?? AppContext.BaseDirectory
            };

            if (request.ArgumentList is not null)
            {
                foreach (var argument in request.ArgumentList) startInfo.ArgumentList.Add(argument);
            }
            else
            {
                startInfo.Arguments = request.Arguments ?? string.Empty;
            }

            if (request.OutputEncoding is not null)
            {
                startInfo.StandardOutputEncoding = request.OutputEncoding;
                startInfo.StandardErrorEncoding = request.OutputEncoding;
            }

            if (request.Environment is not null)
            {
                foreach (var pair in request.Environment) startInfo.Environment[pair.Key] = pair.Value;
            }

            var process = new Process { StartInfo = startInfo };
            try
            {
                process.Start();
            }
            catch (Exception ex)
            {
                process.Dispose();
                throw new InvalidOperationException(
                    $"后台进程启动失败：{request.Executable}（{ex.Message}）");
            }

            var limitChars = Math.Max(4, scriptOptions.BackgroundOutputLimitKb) * 1024;
            var stdoutPath = string.IsNullOrWhiteSpace(request.LogDirectory)
                ? null
                : Path.Combine(request.LogDirectory, id + ".out.log");
            var stderrPath = string.IsNullOrWhiteSpace(request.LogDirectory)
                ? null
                : Path.Combine(request.LogDirectory, id + ".err.log");

            var stdout = new ShellOutputBuffer(limitChars, stdoutPath);
            var stderr = new ShellOutputBuffer(limitChars, stderrPath);
            var stdoutPump = PumpAsync(process.StandardOutput, stdout, id);
            var stderrPump = PumpAsync(process.StandardError, stderr, id);

            var shell = new BackgroundShell(
                id, request.SessionKey, request.Command, request.WorkingDirectory,
                process, stdout, stderr, stdoutPump, stderrPump);

            _shells[id] = shell;
            Logger.Info($"后台进程已启动: {id} pid={shell.Pid} cmd={request.Command}");
            return shell;
        }
    }

    /// <summary>
    /// 按标识查找后台进程（含已退出的，便于读取最后输出）。
    /// </summary>
    /// <param name="shellId">后台进程标识。</param>
    /// <returns>句柄；不存在时返回 null。</returns>
    public BackgroundShell? Find(string shellId)
    {
        if (string.IsNullOrWhiteSpace(shellId)) return null;

        lock (_gate)
        {
            return _shells.TryGetValue(shellId.Trim(), out var shell) ? shell : null;
        }
    }

    /// <summary>
    /// 终止指定会话的全部后台进程（会话删除/卸载时调用）。
    /// </summary>
    /// <param name="sessionKey">会话键。</param>
    /// <returns>实际终止的进程数。</returns>
    public int KillSession(string sessionKey)
    {
        if (string.IsNullOrWhiteSpace(sessionKey)) return 0;

        BackgroundShell[] targets;
        lock (_gate)
        {
            targets = _shells.Values
                .Where(shell => string.Equals(shell.SessionKey, sessionKey, StringComparison.Ordinal))
                .ToArray();
        }

        var killed = 0;
        foreach (var shell in targets)
        {
            if (shell.Kill()) killed++;

            // 会话已卸载，没有人会再读这些句柄：连同缓冲一起丢掉，
            // 否则每个已终止的进程都要占到最后一次 TrimLocked 或宿主退出。
            lock (_gate)
            {
                _shells.Remove(shell.Id, out _);
            }
            shell.Dispose();
        }
        return killed;
    }

    /// <summary>移除超出保留上限的已退出句柄（优先丢最旧的）。</summary>
    private void TrimLocked()
    {
        if (_shells.Count < MaxTrackedShells) return;

        var stale = _shells
            .Where(pair => pair.Value.Status != BackgroundShellStatus.Running)
            .OrderBy(pair => pair.Value.StartedAt)
            .Take(_shells.Count - MaxTrackedShells + 1)
            .Select(pair => pair.Key)
            .ToArray();

        foreach (var key in stale)
        {
            _shells.Remove(key, out var shell);
            shell?.Dispose();
        }
    }

    private static async Task PumpAsync(StreamReader reader, ShellOutputBuffer buffer, string shellId)
    {
        var chunk = new char[4096];
        try
        {
            while (true)
            {
                var read = await reader.ReadAsync(chunk, 0, chunk.Length).ConfigureAwait(false);
                if (read <= 0) break;
                buffer.Append(new string(chunk, 0, read));
            }
        }
        catch (Exception ex)
        {
            Logger.Debug($"后台进程输出读取结束: {shellId}（{ex.GetType().Name}）");
        }
    }

    /// <summary>宿主退出时终止所有后台进程。</summary>
    public void Dispose()
    {
        BackgroundShell[] shells;
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            shells = _shells.Values.ToArray();
            _shells.Clear();
        }

        foreach (var shell in shells)
        {
            try { shell.Dispose(); } catch { }
        }
    }
}