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
*命名空间：LuBan.AIAgent.Tools.Script
*文件名： ScriptToolPlugin
*版本号： V1.0.0.0
*唯一标识：10c2d395-bdc9-4643-a22c-8ef337c4cbb9
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/7/31
*描述：脚本工具插件
*
*=================================================
*修改标记
*修改时间：2026/7/31
*修改人： yswenli
*版本号： V1.0.0.0
*描述：脚本工具插件
*
*****************************************************************************/

namespace LuBan.AIAgent.Tools.Script;

/// <summary>
/// 脚本工具插件
/// </summary>
public class ScriptToolPlugin : ILuBanToolPlugin
{
    private readonly ScriptToolOptions _options;
    private readonly ProcessRunner _processRunner;
    private readonly LuaScriptRunner _luaRunner;
    private readonly ShellEnvironmentDetector _shellDetector;
    private readonly BackgroundShellRegistry _backgroundShells;

    /// <summary>
    /// 创建 ScriptToolPlugin 实例
    /// </summary>
    /// <param name="options">配置选项</param>
    /// <param name="processRunner">进程执行器</param>
    /// <param name="luaRunner">内嵌 Lua 沙箱执行器</param>
    /// <param name="shellDetector">Shell 环境探测器</param>
    /// <param name="backgroundShells">后台进程注册表（提供 runInBackground 与 BashOutput/KillShell）</param>
    public ScriptToolPlugin(
        IOptions<LuBanAgentOptions> options,
        ProcessRunner processRunner,
        LuaScriptRunner luaRunner,
        ShellEnvironmentDetector shellDetector,
        BackgroundShellRegistry backgroundShells)
    {
        _options = options.Value.Tools.Script;
        _processRunner = processRunner;
        _luaRunner = luaRunner;
        _shellDetector = shellDetector;
        _backgroundShells = backgroundShells;
    }

    /// <summary>
    /// 工具分组名称
    /// </summary>
    public string GroupName => "script";

    /// <summary>
    /// 工具分组描述
    /// </summary>
    public string? Description => "脚本执行工具，支持 Shell、Lua、Python 等脚本执行";

    /// <summary>
    /// 获取工具函数列表
    /// </summary>
    /// <param name="sp">服务提供者</param>
    /// <returns>工具函数列表</returns>
    public IReadOnlyList<AIFunction> GetTools(DiContainer sp, ToolGroupOptions? toolsOptions = null)
    {
        var opts = toolsOptions?.Script ?? _options;
        var confirmationService = sp.GetRequiredService<IToolConfirmationService>();
        // 会话上下文提供当前工作区根：工具未指定工作目录时以它为默认值，
        // 避免所有会话都落在宿主进程目录（多用户/多项目会互相串目录）
        var sessionContext = sp.GetService<ISessionContext>();
        var toolGroup = new ScriptToolGroup(
            opts, _processRunner, _luaRunner, _shellDetector, confirmationService, sessionContext, _backgroundShells);
        return new List<AIFunction>
        {
            AIFunctionFactoryHelper.Create(toolGroup, nameof(ScriptToolGroup.RunShellAsync), name: "Bash"),
            AIFunctionFactoryHelper.Create(toolGroup, nameof(ScriptToolGroup.BashOutputAsync), name: "BashOutput"),
            AIFunctionFactoryHelper.Create(toolGroup, nameof(ScriptToolGroup.KillShellAsync), name: "KillShell"),
            AIFunctionFactoryHelper.Create(toolGroup, nameof(ScriptToolGroup.RunLuaAsync)),
            AIFunctionFactoryHelper.Create(toolGroup, nameof(ScriptToolGroup.RunPythonAsync))
        };
    }

    /// <summary>
    /// 判断插件是否启用
    /// </summary>
    /// <param name="options">配置选项</param>
    /// <returns>是否启用</returns>
    public bool IsEnabled(LuBanAgentOptions options) => options.Tools.Script.Enabled;
}

/// <summary>
/// 脚本工具分组
/// </summary>
public class ScriptToolGroup
{
    private readonly ScriptToolOptions _options;
    private readonly ProcessRunner _processRunner;
    private readonly LuaScriptRunner _luaRunner;
    private readonly ShellEnvironmentDetector _shellDetector;
    private readonly IToolConfirmationService _confirmationService;
    private readonly ISessionContext? _sessionContext;
    private readonly BackgroundShellRegistry? _backgroundShells;

    /// <summary>
    /// 创建 ScriptToolGroup 实例
    /// </summary>
    /// <param name="options">配置选项</param>
    /// <param name="processRunner">进程执行器</param>
    /// <param name="luaRunner">内嵌 Lua 沙箱执行器</param>
    /// <param name="shellDetector">Shell 环境探测器</param>
    /// <param name="confirmationService">工具调用确认服务</param>
    /// <param name="sessionContext">会话上下文（可空；提供当前工作区根，作为默认工作目录）</param>
    /// <param name="backgroundShells">后台进程注册表（可空；为空时 runInBackground 返回不可用）</param>
    public ScriptToolGroup(
        ScriptToolOptions options,
        ProcessRunner processRunner,
        LuaScriptRunner luaRunner,
        ShellEnvironmentDetector shellDetector,
        IToolConfirmationService confirmationService,
        ISessionContext? sessionContext = null,
        BackgroundShellRegistry? backgroundShells = null)
    {
        _options = options;
        _processRunner = processRunner;
        _luaRunner = luaRunner;
        _shellDetector = shellDetector;
        _confirmationService = confirmationService;
        _sessionContext = sessionContext;
        _backgroundShells = backgroundShells;
    }

    /// <summary>
    /// 当前会话键：后台进程按它隔离与计数。
    /// </summary>
    /// <remarks>
    /// 会话上下文缺失（如孤立容器）时退化为固定键，此时同进程内的调用共享同一份配额。
    /// </remarks>
    private string SessionKey => _sessionContext?.SessionId ?? "(default)";

    /// <summary>
    /// 解析实际工作目录：空白用会话工作区根；相对路径按该根展开；绝对路径原样。
    /// </summary>
    /// <param name="requested">工具传入的工作目录（可空）。</param>
    /// <returns>用于启动外部进程的工作目录；无上下文且未指定时返回 null（沿用既有默认）。</returns>
    private string? ResolveWorkingDirectory(string? requested)
    {
        var root = _sessionContext?.EffectiveRoot;
        if (string.IsNullOrWhiteSpace(root))
        {
            return requested;
        }

        if (string.IsNullOrWhiteSpace(requested))
        {
            return root;
        }

        try
        {
            return Path.IsPathFullyQualified(requested)
                ? requested
                : Path.GetFullPath(Path.Combine(root, requested));
        }
        catch
        {
            // 非法路径保持原样，交给执行器按既有语义报错
            return requested;
        }
    }

    /// <summary>
    /// 执行 Shell 命令
    /// </summary>
    /// <param name="command">要执行的命令</param>
    /// <param name="workingDirectory">工作目录（可选）</param>
    /// <param name="cancellationToken">取消令牌（由框架注入）。按 Esc 取消时须终止外部进程，否则残留进程会占住会话回合。</param>
    /// <returns>执行结果</returns>
    [Description("执行 Shell 命令（Windows 通常为 pwsh，类 Unix 为 bash；按返回的 shell 字段写语法）。默认超时普通 120s、构建类 15min，timeoutMs 可覆盖（毫秒）；超时会终止并返回已产生输出。长驻进程用 runInBackground=true，返回 shellId 后用 BashOutput(untilExit=true) 一次等到结束、KillShell 结束；不要反复短轮询。失败时按返回的 syntaxHint 修正，不要原样重跑。")]
    [System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessage("Trimming", "IL2026", 
        Justification = "JSON 序列化仅用于简单结果类型，已通过 JsonSerializerOptions 处理")]
    /// <summary>
    /// 在自动探测的 Shell 环境中执行命令，返回退出码与输出。
    /// </summary>
    /// <param name="command">待执行的命令文本，需符合所选解释器语法。</param>
    /// <param name="workingDirectory">命令的工作目录；为空时用默认目录。</param>
    /// <param name="runInBackground">
    /// 是否后台执行。为 true 时命令启动后立即返回（shellId/pid），进程存活到 KillShell、自身退出或宿主退出；
    /// 输出通过 BashOutput 按增量读取。后台执行不受 <paramref name="timeoutMs"/> 约束。
    /// </param>
    /// <param name="timeoutMs">
    /// 本次调用允许的执行时长（毫秒）。为空或 ≤0 时用配置的默认值；非空时收敛到 [1000, MaxTimeout]，
    /// 避免模型传入超大值把一次调用挂死整个回合。
    /// </param>
    /// <param name="cancellationToken">取消令牌，取消时终止外部进程（后台执行不受此令牌影响）。</param>
    /// <returns>包含 shell、exitCode 与标准输出的工具结果。</returns>
    public async Task<ToolResult<string>> RunShellAsync(
        string command, string? workingDirectory = null, bool runInBackground = false,
        int? timeoutMs = null, CancellationToken cancellationToken = default)
    {
        // 先解析工作目录，确认框里展示的就是实际执行目录
        var resolvedWorkingDirectory = ResolveWorkingDirectory(workingDirectory);
        var effectiveTimeoutMs = ResolveEffectiveTimeoutMs(timeoutMs, command);

        // 确认执行
        var outcome = await _confirmationService.EvaluateAsync(nameof(RunShellAsync), null,
            new Dictionary<string, object?>
            {
                ["command"] = command,
                ["workingDirectory"] = resolvedWorkingDirectory,
                ["runInBackground"] = runInBackground,
                ["timeoutMs"] = effectiveTimeoutMs
            });
        if (outcome == EnumConfirmationOutcome.Planned)
        {
            return ToolResult.Plan<string>();
        }
        if (outcome != EnumConfirmationOutcome.Allowed)
        {
            return ToolResult.Denied<string>();
        }

        try
        {
            // Esc 已在确认阶段触发时不再启动外部进程
            cancellationToken.ThrowIfCancellationRequested();

            // 先探测运行环境，再按其类型构造参数风格与引用方式
            var environment = _shellDetector.Resolve(_options.Shell);
            if (!environment.IsAvailable)
            {
                Logger.Error($"Shell 环境不可用: {environment.Warning}");
                return ToolResult.Fail<string>(
                    $"Shell 工具不可用：{environment.Warning}",
                    new
                    {
                        exitCode = -1,
                        stdout = "",
                        stderr = environment.Warning,
                        durationMs = 0,
                        timedOut = false,
                        shell = environment.Name,
                        platform = environment.Platform
                    }.ToJson());
            }

            var shellCommand = ShellEnvironmentDetector.BuildCommand(environment, command);

            // 后台执行：只负责把进程拉起来，随后立刻把句柄回传给模型；
            // 进程生命周期与本次工具调用解耦，不挂回合/工具取消令牌。
            if (runInBackground)
            {
                return StartBackgroundShell(environment, shellCommand, command, resolvedWorkingDirectory);
            }

            var result = await _processRunner.RunAsync(
                shellCommand.Executable,
                shellCommand.Arguments ?? string.Empty,
                resolvedWorkingDirectory,
                stdin: null,
                timeoutMs: effectiveTimeoutMs,
                cancellationToken: cancellationToken,
                argumentList: shellCommand.ArgumentList,
                outputEncoding: Encoding.UTF8);

            // 失败时诊断 bash 写法与当前解释器的差异：把「片段 + 原因 + 等价写法」回传，
            // 模型可直接在下一轮改写重试，而不是从原始 stderr 里猜。
            var advice = ShellSyntaxAdvisor.Analyze(
                environment, command, result.ExitCode, result.StandardError, result.TimedOut);

            // 非语法类失败（退出码非 0 / 超时）没有 syntaxHint 时补一条可操作引导：
            // 否则模型只看到原始 stderr，容易原样重跑或直接放弃，导致同一错误反复出现
            var guidance = advice.Message
                ?? BuildFailureGuidance(
                    result.TimedOut, result.ExitCode, result.StandardError, environment.Name, effectiveTimeoutMs);

            // 大输出先落盘再截头尾：全文可补读，内联部分也不会被宿主二次截断丢掉中段路径
            var output = PrepareForegroundOutput(result.StandardOutput, result.StandardError);
            if (output.LogPath is not null)
            {
                var spillNote = $"命令输出较大（{output.TotalChars:N0} 字符），完整内容已写入 {output.LogPath}；"
                    + "需要后续内容时用 Read 传 offset/limit 分页读取，不要原样重跑同一条命令。";
                guidance = string.IsNullOrEmpty(guidance) ? spillNote : $"{guidance}\n{spillNote}";
            }

            return ToolResult.Ok<string>(new
            {
                exitCode = result.ExitCode,
                stdout = output.Stdout,
                stderr = output.Stderr,
                durationMs = result.DurationMs,
                timedOut = result.TimedOut,
                shell = environment.Name,
                shellPath = environment.Executable,
                platform = environment.Platform,
                commandLine = shellCommand.Display,
                warning = environment.Warning,
                stdoutLog = output.StdoutLog,
                stderrLog = output.StderrLog,
                stdoutTruncated = output.StdoutTruncated,
                stderrTruncated = output.StderrTruncated,
                outputChars = output.TotalChars,
                syntaxHint = ShellSyntaxAdvisor.ToResultHints(advice)?.Select(h => new
                {
                    fragment = h.Fragment,
                    reason = h.Reason,
                    suggestion = h.Suggestion
                }).ToArray()
            }.ToJson(), guidance);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Esc 取消：向上抛出，交由框架按"回合已取消"收尾；
            // 若在此处吞成失败结果，宿主会误以为是命令执行失败而继续跑完整个回合。
            throw;
        }
        catch (Exception ex)
        {
            Logger.Error("Shell 执行异常", ex, command);
            var environment = _shellDetector.Resolve(_options.Shell);
            return ToolResult.Fail<string>($"执行失败: {ex.Message}", new
            {
                exitCode = -1,
                stdout = "",
                stderr = $"执行失败: {ex.Message}",
                durationMs = 0,
                timedOut = false,
                shell = environment.Name,
                platform = environment.Platform
            }.ToJson());
        }
    }

    /// <summary>
    /// 解析本次调用的生效超时：未指定时按命令类型取默认值（普通 120s / 长命令 15 分钟），
    /// 指定时收敛到 [1000, MaxTimeout]。收敛是必须的：模型可能给出远超需要的值（如 1200000），
    /// 一次调用就能把回合挂住。
    /// </summary>
    /// <param name="requested">模型传入的超时（毫秒），可为空。</param>
    /// <param name="command">命令文本，用于识别长命令（安装依赖、编译、构建）。</param>
    /// <returns>生效的超时（毫秒）。</returns>
    private int ResolveEffectiveTimeoutMs(int? requested, string? command)
    {
        if ((requested is null or <= 0) && IsLongRunningCommand(command))
        {
            var longRunning = _options.LongRunningTimeout > 0 ? _options.LongRunningTimeout : 900000;
            return ResolveTimeoutMs(longRunning);
        }

        return ResolveTimeoutMs(requested);
    }

    /// <summary>
    /// 命令是否属于「本来就慢」的类型：安装依赖、编译、打包、浏览器驱动安装。
    /// </summary>
    /// <remarks>
    /// 按子串匹配而不是解析命令行：这些命令在不同包管理器下的写法差异很大
    /// （<c>npm --prefix x run build</c>、<c>pnpm -C x build</c>），关键词命中即可；
    /// 误判只会让超时更宽松，代价小于把构建半途杀掉（产物不完整、被误判成编译失败）。
    /// </remarks>
    /// <param name="command">命令文本，可为空。</param>
    /// <returns>命中长命令特征返回 true。</returns>
    private static bool IsLongRunningCommand(string? command)
    {
        if (string.IsNullOrWhiteSpace(command))
        {
            return false;
        }

        var text = command.ToLowerInvariant();
        foreach (var keyword in LongRunningCommandKeywords)
        {
            if (text.Contains(keyword, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>长命令特征词：安装 / 编译 / 打包 / 驱动安装。</summary>
    private static readonly string[] LongRunningCommandKeywords =
    [
        "npm ", "pnpm ", "yarn ", "npx ",
        "vite build", "vite preview", "webpack", "tsc ", "next build", "ng build",
        "mvn ", "mvnw", "gradle", "msbuild", "dotnet build", "dotnet test", "dotnet publish", "dotnet restore", "dotnet pack",
        "cargo build", "cargo run", "cargo test", "cargo install", "go build", "go test", "cmake ",
        "pip install", "poetry install", "composer install", "bundle install", "nuget restore",
        "docker build", "docker compose", "playwright install"
    ];

    /// <summary>
    /// 解析本次调用的生效超时：未指定时用配置默认值，指定时收敛到 [1000, MaxTimeout]。
    /// 收敛是必须的：模型可能给出远超需要的值（如 1200000），一次调用就能把回合挂住。
    /// </summary>
    /// <param name="requested">模型传入的超时（毫秒），可为空。</param>
    /// <returns>生效的超时（毫秒）。</returns>
    private int ResolveTimeoutMs(int? requested)
    {
        var max = _options.MaxTimeout > 0 ? _options.MaxTimeout : 1200000;
        var fallback = _options.DefaultTimeout > 0 ? _options.DefaultTimeout : 120000;
        fallback = Math.Min(fallback, max);

        if (requested is null or <= 0)
        {
            return fallback;
        }

        return Math.Clamp(requested.Value, 1000, max);
    }

    /// <summary>
    /// 命令失败但未命中语法差异时，生成给模型的引导：定位原因 → 限定重试次数 → 仍失败则告知用户。
    /// </summary>
    /// <param name="timedOut">是否因超时被终止。</param>
    /// <param name="exitCode">退出码。</param>
    /// <param name="stderr">标准错误输出。</param>
    /// <param name="shellName">实际解释器名称。</param>
    /// <param name="timeoutMs">本工具的超时阈值（毫秒）。</param>
    /// <returns>引导文案；命令成功时返回 <c>null</c>（保持原有结果不变）。</returns>
    private static string? BuildFailureGuidance(
        bool timedOut, int exitCode, string? stderr, string shellName, int timeoutMs)
    {
        if (!timedOut && exitCode == 0)
        {
            return null;
        }

        const string RetryRule =
            "同一问题最多尝试 3 次，每次必须换一种改法，禁止原样重复同一条命令；"
            + "3 次仍无法解决就停止重试，把失败现象、已尝试的改法和建议一并告诉用户，不要沉默或假装成功。";

        if (timedOut)
        {
            return $"命令超过 {timeoutMs}ms 未结束已被终止（shell={shellName}）；已产生的输出已随结果返回，可据此判断卡在哪一步。"
                + "请缩窄处理范围、拆分命令，或改用 runInBackground=true 启动后用 BashOutput 轮询；"
                + "确需更长时限时可显式传 timeoutMs（受宿主上限约束），不要原样重跑同一条超时命令。" + RetryRule;
        }

        var detail = string.IsNullOrWhiteSpace(stderr) ? "（stderr 为空）" : stderr.Trim();
        const int MaxDetail = 600;
        if (detail.Length > MaxDetail)
        {
            detail = detail[..MaxDetail] + "…";
        }

        return $"命令执行失败（exitCode={exitCode}，shell={shellName}）。stderr：{detail}\n"
            + "请先按 stderr 定位原因再调整参数重试：确认路径存在、引号与转义匹配当前解释器、"
            + "参数顺序与工作目录（默认会话根）正确、编码一致；必要时换成更简单的等价命令。"
            + RetryRule;
    }

    /// <summary>
    /// 启动后台 Shell 进程并把句柄回传给模型。
    /// </summary>
    private ToolResult<string> StartBackgroundShell(
        ShellEnvironment environment, ShellCommand shellCommand, string command, string? workingDirectory)
    {
        if (_backgroundShells is null)
        {
            return ToolResult.Fail<string>("后台执行不可用：宿主未注册后台进程注册表。");
        }

        try
        {
            var shell = _backgroundShells.Start(new BackgroundShellStartRequest(
                SessionKey: SessionKey,
                Command: command,
                Executable: shellCommand.Executable,
                ArgumentList: shellCommand.ArgumentList,
                Arguments: shellCommand.Arguments,
                WorkingDirectory: workingDirectory,
                OutputEncoding: Encoding.UTF8,
                LogDirectory: ResolveShellLogDirectory()));

            Logger.Info($"Bash 后台进程已启动: {shell.Id} pid={shell.Pid}");

            return ToolResult.Ok<string>(new
            {
                shellId = shell.Id,
                pid = shell.Pid,
                status = shell.Status.ToString().ToLowerInvariant(),
                shell = environment.Name,
                shellPath = environment.Executable,
                platform = environment.Platform,
                commandLine = shellCommand.Display,
                workingDirectory = shell.WorkingDirectory,
                stdoutLog = shell.StdoutLogPath,
                stderrLog = shell.StderrLogPath
            }.ToJson(),
                $"后台进程已启动（shellId={shell.Id}，pid={shell.Pid}）。用 BashOutput 读取输出，用 KillShell 结束。");
        }
        catch (InvalidOperationException ex)
        {
            Logger.Warn($"Bash 后台进程启动失败: {ex.Message}");
            return ToolResult.Fail<string>(ex.Message);
        }
        catch (Exception ex)
        {
            Logger.Error("Bash 后台进程启动异常", ex, command);
            return ToolResult.Fail<string>($"后台进程启动失败: {ex.Message}");
        }
    }

    /// <summary>后台进程日志目录：优先会话临时目录，其次系统临时目录。</summary>
    private string ResolveShellLogDirectory()
    {
        try
        {
            var temp = _sessionContext?.ResolveTempDirectory();
            if (!string.IsNullOrWhiteSpace(temp)) return Path.Combine(temp, "shells");
        }
        catch
        {
            // 解析失败回落系统临时目录
        }

        return Path.Combine(Path.GetTempPath(), "luban-agent", "shells");
    }

    /// <summary>
    /// 前台命令输出落盘 + 内联头尾截断。
    /// </summary>
    /// <param name="stdout">完整标准输出。</param>
    /// <param name="stderr">完整标准错误。</param>
    /// <returns>内联输出、日志路径与截断标记。</returns>
    /// <remarks>
    /// 超过阈值才落盘：小输出保持原样，避免无意义的磁盘写入。
    /// 落盘失败时退化为纯头尾截断（内联提示会说明全文不可用），仍比宿主截断后中段永久丢失可控。
    /// </remarks>
    private ForegroundOutput PrepareForegroundOutput(string stdout, string stderr)
    {
        var total = (long)stdout.Length + stderr.Length;
        var threshold = _options.ForegroundOutputSpillChars > 0 ? _options.ForegroundOutputSpillChars : 16000;
        if (total <= threshold)
        {
            return new ForegroundOutput(stdout, stderr, null, null, false, false, null, total);
        }

        var headChars = Math.Max(500, _options.ForegroundOutputHeadChars);
        var tailChars = Math.Max(0, _options.ForegroundOutputTailChars);

        string? stdoutPath = null;
        string? stderrPath = null;
        try
        {
            var dir = ResolveShellLogDirectory();
            Directory.CreateDirectory(dir);
            var baseName = $"bash-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}";
            var utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

            if (stdout.Length > 0)
            {
                stdoutPath = Path.Combine(dir, baseName + ".out.log");
                File.WriteAllText(stdoutPath, stdout, utf8);
            }

            if (stderr.Length > 0)
            {
                stderrPath = Path.Combine(dir, baseName + ".err.log");
                File.WriteAllText(stderrPath, stderr, utf8);
            }
        }
        catch (Exception ex)
        {
            Logger.Error("Shell 输出落盘失败，退化为头尾截断", ex);
            stdoutPath = null;
            stderrPath = null;
        }

        var inlineOut = TruncateStream(stdout, headChars, tailChars, stdoutPath, "stdout");
        var inlineErr = TruncateStream(stderr, headChars, tailChars, stderrPath, "stderr");
        var logPath = stdoutPath is not null && stderrPath is not null
            ? $"stdout: {stdoutPath}；stderr: {stderrPath}"
            : stdoutPath ?? stderrPath;

        return new ForegroundOutput(
            inlineOut.Text, inlineErr.Text,
            stdoutPath, stderrPath,
            inlineOut.Truncated, inlineErr.Truncated,
            logPath, total);
    }

    /// <summary>把单段输出截成「头部 + 省略说明 + 尾部」，并写明完整内容位置。</summary>
    private static (string Text, bool Truncated) TruncateStream(
        string text, int headChars, int tailChars, string? logPath, string streamName)
    {
        if (text.Length <= headChars + tailChars + 200)
        {
            return (text, false);
        }

        var omitted = text.Length - headChars - tailChars;
        var note = logPath is null
            ? $"\n\n[... {streamName} 已省略 {omitted:N0} 字符；完整内容未落盘，必要时请缩小命令输出范围后重跑 ...]\n\n"
            : $"\n\n[... {streamName} 已省略 {omitted:N0} 字符；完整内容见 {logPath}，可用 Read 传 offset/limit 分页读取 ...]\n\n";

        var builder = new StringBuilder(headChars + note.Length + tailChars);
        builder.Append(text.AsSpan(0, headChars)).Append(note);
        if (tailChars > 0)
        {
            builder.Append(text.AsSpan(text.Length - tailChars));
        }

        return (builder.ToString(), true);
    }

    /// <summary>
    /// 前台输出的内联视图。
    /// </summary>
    private sealed record ForegroundOutput(
        string Stdout,
        string Stderr,
        string? StdoutLog,
        string? StderrLog,
        bool StdoutTruncated,
        bool StderrTruncated,
        string? LogPath,
        long TotalChars);

    /// <summary>
    /// 按标识取<b>本会话</b>的后台进程。
    /// </summary>
    /// <param name="shellId">后台进程标识。</param>
    /// <returns>本会话的句柄；不存在或属于其它会话时返回 null。</returns>
    /// <remarks>
    /// <c>shellId</c> 会出现在工具结果与日志里，若只按标识查表，任一会话拿到别人的 id
    /// 就能读它的输出、杀它的进程（后台进程常驻本地服务/端口）。
    /// 归属不符时按「未找到」返回，不暴露该 id 是否存在。
    /// </remarks>
    private BackgroundShell? FindOwnedShell(string shellId)
    {
        var shell = _backgroundShells?.Find(shellId);
        return shell is not null
               && string.Equals(shell.SessionKey, SessionKey, StringComparison.Ordinal)
            ? shell
            : null;
    }

    /// <summary>
    /// 读取后台进程自上次调用以来的新增输出。
    /// </summary>
    /// <param name="shellId">启动时返回的后台进程标识。</param>
    /// <param name="waitSeconds">最多等待新输出（或进程结束）的秒数；0 表示立即返回。</param>
    /// <param name="untilExit">
    /// 是否等到进程结束再返回。构建/下载/安装这类会持续打进度输出的进程应传 true：
    /// 中间输出只累积、不唤醒模型；为 false 时保持旧行为（一有新输出就返回）。
    /// </param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>新增输出、进程状态与退出码。</returns>
    [Description("读取 runInBackground 启动的后台进程的输出，返回 status（running/exited/killed）、exitCode、stdout、stderr。等待构建/下载/安装这类会持续打进度输出的进程时传 untilExit=true，一次等到结束；只有需要边跑边看日志时才省略该参数（省略即「有新输出就返回」，会产生大量空转轮询）。untilExit 等待期间会占住工作区，不要和 Read/Write 等文件工具放在同一条消息里并发调用。")]
    public async Task<ToolResult<string>> BashOutputAsync(
        [Description("启动时返回的后台进程标识（如 sh-1a2b3c4d）。")] string shellId,
        [Description("最多等待多少秒；0 表示立即返回。untilExit=true 时表示本次最长等待时长（省略或传 0 按 300 秒，上限 600 秒）。")] int waitSeconds = 0,
        [Description("是否等到进程结束再返回；构建/下载/安装传 true，需要实时看日志保持 false。")] bool untilExit = false,
        CancellationToken cancellationToken = default)
    {
        var shell = FindOwnedShell(shellId);
        if (shell is null)
        {
            return ToolResult.Fail<string>(
                $"未找到后台进程：{shellId}。请使用 Bash(runInBackground=true) 返回的 shellId。");
        }

        try
        {
            // untilExit 是一次「等结束」的语义：允许更长的单次等待，但仍有硬上限，
            // 避免交互式进程把整个回合挂死（到点返回 running，由模型决定是否继续等）。
            var maxWaitSeconds = untilExit ? 600 : 300;
            // untilExit=true 却漏传 waitSeconds 时按 300 秒等：否则立刻返回 running，
            // 模型会以为「等不到」继续轮询，正好回到本参数要消除的空转。
            var effectiveWait = untilExit && waitSeconds <= 0 ? 300 : waitSeconds;
            var deadline = DateTimeOffset.UtcNow.AddSeconds(Math.Clamp(effectiveWait, 0, maxWaitSeconds));
            var startedAt = DateTimeOffset.UtcNow;

            // 累积缓冲只保留末尾：长构建日志可能有几十 MB，模型需要的通常是尾部（错误/结果），
            // 完整内容另有 stdoutLog/stderrLog 落盘文件。
            var capChars = Math.Max(4096, _options.BackgroundOutputLimitKb * 1024);
            var stdoutBuffer = new StringBuilder();
            var stderrBuffer = new StringBuilder();
            var droppedChars = 0;

            var truncated = false;
            while (true)
            {
                var chunk = shell.ReadNewOutput();
                var hasOutput = chunk.Truncated
                                || !string.IsNullOrEmpty(chunk.Stdout)
                                || !string.IsNullOrEmpty(chunk.Stderr);

                if (untilExit || hasOutput)
                {
                    droppedChars += AppendTail(stdoutBuffer, chunk.Stdout, capChars);
                    droppedChars += AppendTail(stderrBuffer, chunk.Stderr, capChars);
                    truncated |= chunk.Truncated;
                }

                // 默认语义保持不变：一有新输出就交给模型（实时看日志的能力不能丢）
                if (!untilExit && hasOutput) break;
                if (shell.Status != BackgroundShellStatus.Running) break;
                if (DateTimeOffset.UtcNow >= deadline) break;

                await Task.Delay(200, cancellationToken).ConfigureAwait(false);
            }

            // 因「有新输出」提前返回时，给进程一个很短的沉降窗口再看是否已结束：
            // 命令往往打完最后一行就退出，多等 300ms 就能直接报 exited，省掉模型又一次空转轮询。
            if (!untilExit && shell.Status == BackgroundShellStatus.Running)
            {
                var settleDeadline = DateTimeOffset.UtcNow.AddMilliseconds(300);
                while (shell.Status == BackgroundShellStatus.Running && DateTimeOffset.UtcNow < settleDeadline)
                {
                    await Task.Delay(50, cancellationToken).ConfigureAwait(false);
                }
            }

            // 进程刚退出时输出泵可能还没读完最后一段：给一点收尾时间再补读一次
            if (shell.Status != BackgroundShellStatus.Running)
            {
                await shell.DrainAsync(TimeSpan.FromMilliseconds(500)).ConfigureAwait(false);
                var tail = shell.ReadNewOutput();
                droppedChars += AppendTail(stdoutBuffer, tail.Stdout, capChars);
                droppedChars += AppendTail(stderrBuffer, tail.Stderr, capChars);
                truncated |= tail.Truncated;
            }

            var output = new BackgroundShellOutput(stdoutBuffer.ToString(), stderrBuffer.ToString(), truncated);

            // 进度条（\r 刷新）对模型没有信息量，折叠成最后一次刷新的内容再返回
            var stdout = CollapseProgressLines(output.Stdout);
            var stderr = CollapseProgressLines(output.Stderr);
            var waitedMs = (long)(DateTimeOffset.UtcNow - startedAt).TotalMilliseconds;
            var status = shell.Status;

            var stdoutLog = shell.StdoutLogPath;
            var stderrLog = shell.StderrLogPath;
            var dropped = droppedChars > 0;
            var message = status != BackgroundShellStatus.Running
                ? $"后台进程已结束（status={status.ToString().ToLowerInvariant()}，exitCode={shell.ExitCode?.ToString(CultureInfo.InvariantCulture) ?? "?"}）。"
                : untilExit
                    ? $"后台进程仍在运行（已等待 {waitedMs / 1000} 秒）。继续等待请再次调用 BashOutput(untilExit=true)，不要改成短轮询。"
                    : null;
            if (dropped)
            {
                var dropNote = $"输出较长，仅保留末尾 {capChars:N0} 字符（已丢弃前 {droppedChars:N0} 字符）；"
                    + $"完整内容见 {stdoutLog ?? stderrLog ?? "进程日志"}。";
                message = string.IsNullOrEmpty(message) ? dropNote : $"{message}\n{dropNote}";
            }

            return ToolResult.Ok<string>(new
            {
                shellId = shell.Id,
                status = status.ToString().ToLowerInvariant(),
                running = status == BackgroundShellStatus.Running,
                pid = shell.Pid,
                exitCode = shell.ExitCode,
                stdout,
                stderr,
                truncated = output.Truncated || dropped,
                waitedMs,
                untilExit,
                command = shell.Command,
                startedAt = shell.StartedAt,
                stdoutLog,
                stderrLog
            }.ToJson(), message);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Logger.Error("读取后台进程输出失败", ex, shellId);
            return ToolResult.Fail<string>($"读取后台进程输出失败: {ex.Message}");
        }
    }

    /// <summary>
    /// 把增量输出追加到累积缓冲，并按上限丢弃最前面的内容（只为保留尾部，避免长构建日志把内存和上下文顶满）。
    /// </summary>
    /// <param name="builder">累积缓冲。</param>
    /// <param name="chunk">本次新增输出。</param>
    /// <param name="capChars">缓冲长度上限（字符）。</param>
    /// <returns>本次因超限被丢弃的字符数。</returns>
    private static int AppendTail(StringBuilder builder, string? chunk, int capChars)
    {
        if (string.IsNullOrEmpty(chunk)) return 0;

        builder.Append(chunk);
        var overflow = builder.Length - capChars;
        if (overflow <= 0) return 0;

        builder.Remove(0, overflow);
        return overflow;
    }

    /// <summary>
    /// 折叠终端进度输出：同一行内的 <c>\r</c> 刷新只保留最后一次内容。
    /// </summary>
    /// <param name="text">原始输出。</param>
    /// <returns>折叠后的输出；行数与末尾换行语义保持不变。</returns>
    /// <remarks>
    /// 下载/安装类命令用 <c>\r</c> 原地刷新进度条，逐帧保留只会把「已下载 37%」这类中间态塞进上下文，
    /// 对模型没有信息量。这里只做「同段取最后一段 + 去掉尾随 \r」，不删行、不合并行。
    /// </remarks>
    internal static string CollapseProgressLines(string? text)
    {
        if (string.IsNullOrEmpty(text) || text.IndexOf('\r') < 0) return text ?? string.Empty;

        var parts = text.Split('\n');
        for (var i = 0; i < parts.Length; i++)
        {
            var part = parts[i];
            if (part.Length > 0 && part[^1] == '\r') part = part[..^1];

            var lastReturn = part.LastIndexOf('\r');
            if (lastReturn >= 0) part = part[(lastReturn + 1)..];

            parts[i] = part;
        }

        return string.Join('\n', parts);
    }

    /// <summary>
    /// 终止后台进程及其子进程树。
    /// </summary>
    /// <param name="shellId">启动时返回的后台进程标识。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>终止结果与进程状态。</returns>
    [Description("终止由 Bash(runInBackground=true) 启动的后台进程及其子进程树。进程已退出时返回 killed=false 与实际状态。")]
    public async Task<ToolResult<string>> KillShellAsync(
        [Description("启动时返回的后台进程标识（如 sh-1a2b3c4d）。")] string shellId,
        CancellationToken cancellationToken = default)
    {
        var shell = FindOwnedShell(shellId);
        if (shell is null)
        {
            return ToolResult.Fail<string>(
                $"未找到后台进程：{shellId}。请使用 Bash(runInBackground=true) 返回的 shellId。");
        }

        var killed = shell.Kill();

        var deadline = DateTimeOffset.UtcNow.AddSeconds(3);
        while (shell.Status == BackgroundShellStatus.Running && DateTimeOffset.UtcNow < deadline)
        {
            await Task.Delay(100, cancellationToken).ConfigureAwait(false);
        }

        return ToolResult.Ok<string>(new
        {
            shellId = shell.Id,
            killed,
            status = shell.Status.ToString().ToLowerInvariant(),
            pid = shell.Pid,
            exitCode = shell.ExitCode
        }.ToJson(),
            killed ? "后台进程已终止。" : "后台进程已不在运行，无需终止。");
    }

    /// <summary>
    /// 执行 Lua 脚本（内嵌 MoonSharp 沙箱，无外部解释器依赖）
    /// </summary>
    /// <param name="script">Lua 脚本内容</param>
    /// <param name="workingDirectory">保留参数仅为签名兼容；内嵌沙箱无文件系统访问能力，该参数不生效。</param>
    /// <param name="cancellationToken">取消令牌（由框架注入）；沙箱为同步执行，仅在进入前检查。</param>
    /// <returns>执行结果</returns>
    [Description("在嵌入式 Lua 沙箱中执行脚本。沙箱无文件系统与系统命令能力，结果通过 print 输出（也可用 return 返回末尾表达式）。")]
    [System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessage("Trimming", "IL2026", 
        Justification = "JSON 序列化仅用于简单结果类型，已通过 JsonSerializerOptions 处理")]
    /// <summary>
    /// 在内嵌 Lua 沙箱中执行脚本，输出取自 print 与末尾表达式。
    /// </summary>
    /// <param name="script">待执行的 Lua 脚本内容。</param>
    /// <param name="workingDirectory">保留参数，沙箱无文件系统访问，不生效。</param>
    /// <param name="cancellationToken">取消令牌，仅在执行前检查。</param>
    /// <returns>包含标准输出与执行状态的工具结果。</returns>
    public async Task<ToolResult<string>> RunLuaAsync(
        string script, string? workingDirectory = null, CancellationToken cancellationToken = default)
    {
        // 确认执行
        var outcome = await _confirmationService.EvaluateAsync(nameof(RunLuaAsync), null,
            new Dictionary<string, object?> { ["script"] = script, ["workingDirectory"] = workingDirectory });
        if (outcome == EnumConfirmationOutcome.Planned)
        {
            return ToolResult.Plan<string>();
        }
        if (outcome != EnumConfirmationOutcome.Allowed)
        {
            return ToolResult.Denied<string>();
        }

        try
        {
            // Esc 取消：内嵌沙箱为同步执行，无法中途打断，仅在进入前检查
            cancellationToken.ThrowIfCancellationRequested();

            // 内嵌沙箱执行：无需外部 lua 解释器；print 与末尾表达式值写入 stdout
            var result = _luaRunner.Execute(script, _options.DefaultTimeout);

            return ToolResult.Ok<string>(new
            {
                exitCode = result.ExitCode,
                stdout = result.StandardOutput,
                stderr = result.StandardError,
                durationMs = result.DurationMs,
                timedOut = result.TimedOut,
                runtime = "moonSharp-soft-sandbox"
            }.ToJson());
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Esc 取消：向上抛出，交由框架按"回合已取消"收尾
            throw;
        }
        catch (Exception ex)
        {
            Logger.Error("Lua 执行异常", ex, script);
            return ToolResult.Fail<string>($"执行失败: {ex.Message}", new
            {
                exitCode = -1,
                stdout = "",
                stderr = $"执行失败: {ex.Message}",
                durationMs = 0,
                timedOut = false,
                runtime = "moonSharp-soft-sandbox"
            }.ToJson());
        }
    }

/// <summary>
/// 执行 Python 脚本
/// </summary>
/// <param name="script">Python 脚本内容</param>
/// <param name="workingDirectory">工作目录（可选）</param>
/// <param name="cancellationToken">取消令牌（由框架注入）。按 Esc 取消时须终止外部进程，否则残留进程会占住会话回合。</param>
/// <returns>执行结果</returns>
[Description("执行 Python 脚本")]
[System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessage("Trimming", "IL2026", 
    Justification = "JSON 序列化仅用于简单结果类型，已通过 JsonSerializerOptions 处理")]
/// <summary>
/// 调用外部 Python 解释器执行脚本，返回退出码与输出。
/// </summary>
/// <param name="script">待执行的 Python 脚本内容。</param>
/// <param name="workingDirectory">脚本的工作目录；为空时用默认目录。</param>
/// <param name="cancellationToken">取消令牌，取消时终止外部进程。</param>
/// <returns>包含 exitCode 与标准输出的工具结果。</returns>
public async Task<ToolResult<string>> RunPythonAsync(
    string script, string? workingDirectory = null, CancellationToken cancellationToken = default)
{
    // 先解析工作目录，确认框里展示的就是实际执行目录
    var resolvedWorkingDirectory = ResolveWorkingDirectory(workingDirectory);

    // 确认执行
    var outcome = await _confirmationService.EvaluateAsync(nameof(RunPythonAsync), null,
        new Dictionary<string, object?> { ["script"] = script, ["workingDirectory"] = resolvedWorkingDirectory });
    if (outcome == EnumConfirmationOutcome.Planned)
    {
        return ToolResult.Plan<string>();
    }
    if (outcome != EnumConfirmationOutcome.Allowed)
    {
        return ToolResult.Denied<string>();
    }

    try
    {
        // Esc 已在确认阶段触发时不再启动外部进程
        cancellationToken.ThrowIfCancellationRequested();

        // 诊断日志：Python 环境
        Logger.Info($"Python 执行: executable={_options.PythonPath}, workingDir={resolvedWorkingDirectory ?? "未指定"}");
        Logger.Debug($"脚本内容（前200字符）:\n{(script.Length > 200 ? script.Substring(0, 200) + "..." : script)}");

        // Python 通过 stdin 执行脚本：python - < script.py
        // 使用 "-" 表示从 stdin 读取，而不是空 arguments（会启动交互模式）
        var result = await _processRunner.RunAsync(
            _options.PythonPath,
            "-",  // "-" 表示从 stdin 读取脚本
            resolvedWorkingDirectory,
            stdin: script,
            timeoutMs: _options.DefaultTimeout,
            cancellationToken: cancellationToken);

        // 诊断日志：执行结果
        Logger.Info($"Python 结果: exitCode={result.ExitCode}, stdout.length={result.StandardOutput.Length}, stderr.length={result.StandardError.Length}, duration={result.DurationMs}ms");
        if (!string.IsNullOrEmpty(result.StandardError))
        {
            Logger.Warn($"Python stderr: {result.StandardError}");
        }

        // 检测可执行文件不存在错误，返回结构化错误供 AI 分析
        if (result.ExitCode == -1 && !string.IsNullOrEmpty(result.StandardError))
        {
            if (result.StandardError.Contains("可执行文件不存在") || result.StandardError.Contains("无法启动"))
            {
                return ToolResult.Fail<string>(
                    $"Python 工具不可用: {_options.PythonPath}。请检查环境配置或联系管理员。",
                    result.StandardError);
            }
        }

        return ToolResult.Ok<string>(new
        {
            exitCode = result.ExitCode,
            stdout = result.StandardOutput,
            stderr = result.StandardError,
            durationMs = result.DurationMs,
            timedOut = result.TimedOut
        }.ToJson());
    }
    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
    {
        // Esc 取消：向上抛出，交由框架按"回合已取消"收尾
        throw;
    }
    catch (Exception ex)
    {
        Logger.Error("Python 执行异常", ex, script);
        return ToolResult.Fail<string>($"执行失败: {ex.Message}", new
        {
            exitCode = -1,
            stdout = "",
            stderr = $"执行失败: {ex.Message}",
            durationMs = 0,
            timedOut = false
        }.ToJson());
    }
}
}
