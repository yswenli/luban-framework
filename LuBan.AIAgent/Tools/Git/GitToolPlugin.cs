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
*命名空间：LuBan.AIAgent.Tools.Git
*文件名： GitToolPlugin
*版本号： V1.0.0.0
*唯一标识：e810ebb6-1627-40ec-a640-52a53537fd70
*当前的用户域：WALLE
*创建人：yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/10/9
*描述：Git 版本控制工具插件与工具组
*
*****************************************************************************/

namespace LuBan.AIAgent.Tools.Git;

/// <summary>
/// Git 工具插件（GroupName="git"，默认启用）。
/// </summary>
public class GitToolPlugin : ILuBanToolPlugin
{
    private readonly GitToolOptions _options;
    private readonly ISessionContext? _sessionContext;
    private readonly IWorktreeCoordinator? _worktrees;

    /// <summary>
    /// 创建 GitToolPlugin 实例。
    /// </summary>
    /// <param name="options">Agent 配置。</param>
    /// <param name="sessionContext">会话上下文（提供有效根，按会话隔离；可为 null）。</param>
    /// <param name="worktrees">worktree 协调器（宿主提供，可选）。</param>
    public GitToolPlugin(
        IOptions<LuBanAgentOptions> options,
        ISessionContext? sessionContext = null,
        IWorktreeCoordinator? worktrees = null)
    {
        _options = options.Value.Tools.Git;
        _sessionContext = sessionContext;
        _worktrees = worktrees;
    }

    /// <inheritdoc />
    public string GroupName => "git";

    /// <inheritdoc />
    public string? Description => "Git 版本控制工具，支持状态、差异、提交、分支、合并、变基、暂存等操作";

    /// <inheritdoc />
    public IReadOnlyList<AIFunction> GetTools(DiContainer sp, ToolGroupOptions? toolsOptions = null)
    {
        var opts = toolsOptions?.Git ?? _options;
        var runner = sp.GetRequiredService<ProcessRunner>();
        var confirmationService = sp.GetRequiredService<IToolConfirmationService>();
        var agentOptions = sp.GetService<IOptions<LuBanAgentOptions>>();
        // 可选：宿主按会话用户提供一次性 Git 凭据环境；未注册时沿用全局 git 配置
        var gitEnvironment = sp.GetService<IGitProcessEnvironmentProvider>();
        Func<string?> workspaceRootProvider = () => _sessionContext?.EffectiveRoot ?? agentOptions?.Value.WorkspaceRoot;

        var group = new GitToolGroup(opts, runner, confirmationService, workspaceRootProvider, _worktrees, _sessionContext, gitEnvironment);

        var tools = new List<AIFunction>
        {
            // 只读：合并为一个 op 分发工具，减少每轮固定的工具定义开销。
            // 写操作刻意保持独立：参数差异大、误操作代价高（reset --hard / push），合并得不偿失。
            AIFunctionFactoryHelper.Create(group, nameof(GitToolGroup.GitReadAsync)),
            // 写
            AIFunctionFactoryHelper.Create(group, nameof(GitToolGroup.GitAddAsync)),
            AIFunctionFactoryHelper.Create(group, nameof(GitToolGroup.GitCommitAsync)),
            AIFunctionFactoryHelper.Create(group, nameof(GitToolGroup.GitCheckoutAsync)),
            AIFunctionFactoryHelper.Create(group, nameof(GitToolGroup.GitSwitchAsync)),
            AIFunctionFactoryHelper.Create(group, nameof(GitToolGroup.GitBranchCreateAsync)),
            AIFunctionFactoryHelper.Create(group, nameof(GitToolGroup.GitCherryPickAsync)),
            AIFunctionFactoryHelper.Create(group, nameof(GitToolGroup.GitRevertAsync)),
            AIFunctionFactoryHelper.Create(group, nameof(GitToolGroup.GitRestoreAsync)),
            AIFunctionFactoryHelper.Create(group, nameof(GitToolGroup.GitMergeAsync)),
            AIFunctionFactoryHelper.Create(group, nameof(GitToolGroup.GitStashAsync)),
            AIFunctionFactoryHelper.Create(group, nameof(GitToolGroup.GitInitAsync)),
            AIFunctionFactoryHelper.Create(group, nameof(GitToolGroup.GitCloneAsync)),
            AIFunctionFactoryHelper.Create(group, nameof(GitToolGroup.GitFetchAsync)),
            AIFunctionFactoryHelper.Create(group, nameof(GitToolGroup.GitPullAsync)),
            AIFunctionFactoryHelper.Create(group, nameof(GitToolGroup.GitPushAsync)),
            AIFunctionFactoryHelper.Create(group, nameof(GitToolGroup.GitResetAsync)),
            AIFunctionFactoryHelper.Create(group, nameof(GitToolGroup.GitRebaseAsync)),
            AIFunctionFactoryHelper.Create(group, nameof(GitToolGroup.GitCleanAsync)),
        };

        // worktree 工具仅在宿主提供协调器时注册
        if (_worktrees is not null)
        {
            tools.Add(AIFunctionFactoryHelper.Create(group, nameof(GitToolGroup.EnterWorktreeAsync)));
            tools.Add(AIFunctionFactoryHelper.Create(group, nameof(GitToolGroup.FinishWorktreeAsync)));
            tools.Add(AIFunctionFactoryHelper.Create(group, nameof(GitToolGroup.AbandonWorktreeAsync)));
            tools.Add(AIFunctionFactoryHelper.Create(group, nameof(GitToolGroup.WorktreeStatus)));
        }

        return tools;
    }

    /// <inheritdoc />
    public bool IsEnabled(LuBanAgentOptions options) => options.Tools.Git.Enabled;
}

/// <summary>
/// Git 工具组：以系统 git 为可执行文件，复用 <see cref="ProcessRunner"/> 执行。
/// 确认语义：以实际仓库工作目录作为确认路径（工作区内免确认、越界逐次确认）。
/// </summary>
public class GitToolGroup
{
    private readonly GitToolOptions _options;
    private readonly ProcessRunner _processRunner;
    private readonly IToolConfirmationService _confirmationService;
    private readonly Func<string?> _workspaceRootProvider;
    private readonly IWorktreeCoordinator? _worktrees;
    private readonly ISessionContext? _sessionContext;
    private readonly IGitProcessEnvironmentProvider? _gitEnvironment;

    /// <summary>
    /// 创建 GitToolGroup 实例。
    /// </summary>
    /// <param name="options">Git 工具配置。</param>
    /// <param name="processRunner">进程执行器。</param>
    /// <param name="confirmationService">工具调用确认服务。</param>
    /// <param name="workspaceRootProvider">工作区根目录提供者（缺省工作目录）。</param>
    /// <param name="worktrees">worktree 协调器（宿主提供，可选）。</param>
    /// <param name="sessionContext">会话上下文（可选，用于 worktree 状态查询与用户身份）。</param>
    /// <param name="gitEnvironment">git 网络命令的进程环境提供者（宿主提供，可选；null 表示沿用全局 git 配置）。</param>
    public GitToolGroup(
        GitToolOptions options,
        ProcessRunner processRunner,
        IToolConfirmationService confirmationService,
        Func<string?> workspaceRootProvider,
        IWorktreeCoordinator? worktrees = null,
        ISessionContext? sessionContext = null,
        IGitProcessEnvironmentProvider? gitEnvironment = null)
    {
        _options = options;
        _processRunner = processRunner;
        _confirmationService = confirmationService;
        _workspaceRootProvider = workspaceRootProvider;
        _worktrees = worktrees;
        _sessionContext = sessionContext;
        _gitEnvironment = gitEnvironment;
    }

    /// <summary>
    /// 仅用于 worktree 工具的最小构造（无 git 执行依赖）。
    /// </summary>
    /// <param name="worktrees">worktree 协调器。</param>
    public GitToolGroup(IWorktreeCoordinator worktrees)
    {
        _worktrees = worktrees;
        _options = new GitToolOptions();
        _processRunner = null!;
        _confirmationService = null!;
        _workspaceRootProvider = static () => null;
    }

    // ─────────────── worktree 工具 ───────────────

    /// <summary>进入 worktree 隔离：创建 worktree 与临时分支。</summary>
    /// <param name="reason">进入原因（用于分支/登记说明）。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [Description("进入 git worktree 隔离环境：在独立目录与临时分支上工作，完成后合并回主分支")]
    public Task<WorktreeSession> EnterWorktreeAsync(
        [Description("进入 worktree 的原因说明")] string reason,
        CancellationToken cancellationToken = default)
        => (_worktrees ?? throw new InvalidOperationException("未配置 worktree 协调器")).BeginAsync(reason, cancellationToken);

    /// <summary>结束当前 worktree：合并回主分支；冲突时返回 Conflict 结果且不清理。</summary>
    /// <param name="cancellationToken">取消令牌。</param>
    [Description("结束当前 worktree 隔离：把临时分支改动合并回主分支；若冲突则返回冲突文件且不清理")]
    public Task<WorktreeMergeResult> FinishWorktreeAsync(CancellationToken cancellationToken = default)
        => (_worktrees ?? throw new InvalidOperationException("未配置 worktree 协调器")).EndAsync(cancellationToken);

    /// <summary>放弃当前 worktree：强制移除并丢弃改动。</summary>
    /// <param name="cancellationToken">取消令牌。</param>
    [Description("放弃当前 worktree 隔离：强制移除 worktree 目录并丢弃其改动")]
    public Task AbandonWorktreeAsync(CancellationToken cancellationToken = default)
        => (_worktrees ?? throw new InvalidOperationException("未配置 worktree 协调器")).AbandonAsync(cancellationToken);

    /// <summary>查询当前会话的活动 worktree 状态。</summary>
    [Description("查询当前会话的活动 worktree 状态（无则返回 null）")]
    public WorktreeSession? WorktreeStatus()
        => _worktrees?.GetActive(_sessionContext?.SessionId ?? "");

    // ─────────────── 执行底座 ───────────────

    private string? ResolveWorkingDirectory(string? workingDirectory)
    {
        var root = _workspaceRootProvider();
        if (string.IsNullOrWhiteSpace(workingDirectory))
            return string.IsNullOrWhiteSpace(root) ? null : Path.GetFullPath(root!);

        var baseDir = string.IsNullOrWhiteSpace(root) ? Directory.GetCurrentDirectory() : root!;
        try
        {
            return Path.GetFullPath(workingDirectory, baseDir);
        }
        catch
        {
            return workingDirectory;
        }
    }

    private static ToolResult<string>? RejectOptionLike(string paramName, string? value)
    {
        if (!string.IsNullOrEmpty(value) && value[0] == '-')
            return ToolResult.Fail<string>($"{paramName} 不能以 '-' 开头（疑似 git 选项注入）：{value}");
        return null;
    }

    /// <summary>
    /// 复制一份参数字典并把其中的字符串值统一脱敏（URL 内嵌凭据），
    /// 供工具确认弹窗使用，避免明文 PAT 泄漏（PRD §4.9.3）。
    /// </summary>
    private static Dictionary<string, object?> MaskArguments(Dictionary<string, object?> arguments)
    {
        if (arguments.Count == 0)
            return arguments;

        var masked = new Dictionary<string, object?>(arguments.Count);
        foreach (var kvp in arguments)
        {
            masked[kvp.Key] = kvp.Value is string s
                ? SecretMasker.MaskUrlCredentials(s)
                : kvp.Value;
        }

        return masked;
    }

    private async Task<ToolResult<string>?> ConfirmOrBlockAsync(
        string toolName, string? path, Dictionary<string, object?> arguments)
    {
        var outcome = await _confirmationService.EvaluateAsync(toolName, path, arguments).ConfigureAwait(false);
        return outcome switch
        {
            EnumConfirmationOutcome.Allowed => null,
            EnumConfirmationOutcome.Planned => ToolResult.Plan<string>(),
            _ => ToolResult.Denied<string>()
        };
    }

    private async Task<ToolResult<string>> RunGitAsync(
        string toolName,
        IReadOnlyList<string> args,
        string? workingDirectory,
        int? timeoutMs,
        bool detectConflict,
        Dictionary<string, object?> arguments,
        CancellationToken cancellationToken = default,
        string? confirmPath = null,
        string? remote = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var dir = ResolveWorkingDirectory(workingDirectory);
        var pathForConfirm = confirmPath ?? dir;
        // 确认弹窗参数统一脱敏，避免含 PAT 的 URL 明文出现在弹窗上（PRD §4.9.3）
        var safeArguments = MaskArguments(arguments);
        if (await ConfirmOrBlockAsync(toolName, pathForConfirm, safeArguments) is { } blocked)
            return blocked;

        // 确认期间可能已被取消（等待用户点击是取消的高发时刻），不要再启动 git 进程
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            var timeout = timeoutMs ?? _options.DefaultTimeout;
            // 命令行会写入 ToolResult 并进入会话记录，同样必须脱敏
            var commandLine = SecretMasker.MaskUrlCredentials("git " + string.Join(" ", args));

            // 网络命令按会话用户注入一次性凭据；返回 null 时不干预，沿用全局 git 配置
            using var environment = await CreateEnvironmentAsync(args, dir, remote, cancellationToken).ConfigureAwait(false);
            IReadOnlyList<string> effectiveArgs = args;
            if (environment is not null)
            {
                var injected = new List<string>(args.Count + 2) { "-c", "credential.helper=" };
                injected.AddRange(args);
                effectiveArgs = injected;
            }

            var result = environment is null
                ? await _processRunner.RunAsync(
                    "git", string.Empty, dir,
                    stdin: null, timeoutMs: timeout,
                    cancellationToken: cancellationToken,
                    argumentList: effectiveArgs, outputEncoding: Encoding.UTF8).ConfigureAwait(false)
                : await _processRunner.RunWithEnvironmentAsync(
                    "git", string.Empty, environment.Environment,
                    workingDir: dir,
                    stdin: null, timeoutMs: timeout,
                    cancellationToken: cancellationToken,
                    argumentList: effectiveArgs, outputEncoding: Encoding.UTF8).ConfigureAwait(false);

            var standardOutput = SanitizeOutput(environment, result.StandardOutput);
            var standardError = SanitizeOutput(environment, result.StandardError);

            if (result.ExitCode == -1 &&
                (standardError.Contains("可执行文件不存在") || standardError.Contains("无法启动")))
            {
                return ToolResult.Fail<string>(
                    "Git 工具不可用：未找到 git 可执行文件。请先安装 Git 并确保其在 PATH 中。",
                    new { exitCode = -1, stdout = "", stderr = standardError, commandLine, workingDirectory = dir }.ToJson());
            }

            if (detectConflict && result.ExitCode != 0)
            {
                var conflicts = await DetectConflictsAsync(dir, timeout, cancellationToken);
                if (conflicts.Count > 0)
                {
                    return ToolResult.Fail<string>(
                        "检测到合并冲突，请手动解决以下文件后告知我继续：\n" + string.Join("\n", conflicts),
                        new
                        {
                            exitCode = result.ExitCode,
                            stdout = standardOutput,
                            stderr = standardError,
                            commandLine,
                            workingDirectory = dir,
                            conflicts
                        }.ToJson());
                }
            }

            var payload = new
            {
                exitCode = result.ExitCode,
                stdout = standardOutput,
                stderr = standardError,
                durationMs = result.DurationMs,
                timedOut = result.TimedOut,
                commandLine,
                workingDirectory = dir
            }.ToJson();

            return result.ExitCode == 0
                ? ToolResult.Ok<string>(payload, "exitCode=0")
                : ToolResult.Fail<string>(
                    FailureMessage(result.ExitCode, standardError, environment is not null),
                    payload);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // 用户取消（Esc）：原样抛出，由宿主终止回合。绝不能转成「执行失败」，
            // 否则模型会把取消当成工具错误继续下一轮，回合无法收尾。
            throw;
        }
        catch (Exception ex)
        {
            return ToolResult.Fail<string>($"执行失败: {ex.Message}");
        }
    }

    /// <summary>网络命令按会话用户准备一次性凭据环境；未注册提供者或未命中凭据时返回 null。</summary>
    private async Task<IGitProcessEnvironment?> CreateEnvironmentAsync(
        IReadOnlyList<string> args,
        string? dir,
        string? remote,
        CancellationToken cancellationToken)
    {
        if (_gitEnvironment is null
            || dir is null
            || args.Count == 0
            || !IsNetworkCommand(args[0]))
        {
            return null;
        }

        var request = new GitProcessRequest(_sessionContext?.UserId, dir, remote);
        try
        {
            return await _gitEnvironment
                .CreateAsync(request, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // 凭据环境准备失败不阻断命令：退回全局 git 配置（失败原因由 git 自身的 stderr 呈现）
            Logger.Warn($"准备 Git 凭据环境失败，回退全局配置（{dir}）：{ex.Message}");
            return null;
        }
    }

    /// <summary>会访问远端的 git 子命令。</summary>
    private static bool IsNetworkCommand(string command)
        => command is "clone" or "fetch" or "pull" or "push";

    /// <summary>注入凭据时对输出脱敏，避免凭据被上游回显后进入会话记录。</summary>
    private static string SanitizeOutput(IGitProcessEnvironment? environment, string text)
        => environment is null || string.IsNullOrEmpty(text) ? text : environment.SanitizeOutput(text);

    /// <summary>失败文案：认证类失败补一句可操作提示（区分「凭据失效」与「没有凭据」）。</summary>
    private static string FailureMessage(int exitCode, string stderr, bool credentialApplied)
    {
        var message = $"git 命令执行失败（exitCode={exitCode}）：{stderr}";
        if (!LooksLikeAuthFailure(stderr))
            return message;

        return message + Environment.NewLine + (credentialApplied
            ? "认证失败：本次使用的 Git 凭据无效或已过期，请更新该仓库域名的凭据。"
            : "认证失败：未找到可用凭据。请保存该仓库域名的 Git 凭据，或在运行环境配置全局 git 凭据。");
    }

    /// <summary>stderr 是否为认证失败特征。</summary>
    private static bool LooksLikeAuthFailure(string text)
    {
        if (string.IsNullOrEmpty(text))
            return false;

        return text.Contains("Authentication failed", StringComparison.OrdinalIgnoreCase)
            || text.Contains("could not read Username", StringComparison.OrdinalIgnoreCase)
            || text.Contains("could not read Password", StringComparison.OrdinalIgnoreCase)
            || text.Contains("terminal prompts disabled", StringComparison.OrdinalIgnoreCase)
            || text.Contains("Access denied", StringComparison.OrdinalIgnoreCase)
            || text.Contains("returned error: 401", StringComparison.OrdinalIgnoreCase)
            || text.Contains("returned error: 403", StringComparison.OrdinalIgnoreCase);
    }

    private async Task<List<string>> DetectConflictsAsync(string? dir, int timeout, CancellationToken cancellationToken = default)
    {
        try
        {
            var conflicts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            var ls = await _processRunner.RunAsync("git", string.Empty, dir, null, timeout,
                cancellationToken: cancellationToken,
                argumentList: new[] { "ls-files", "-u" }, outputEncoding: Encoding.UTF8);
            foreach (var line in ls.StandardOutput.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var tab = line.IndexOf('\t');
                if (tab >= 0 && tab + 1 < line.Length)
                    conflicts.Add(line[(tab + 1)..].Trim());
            }

            var status = await _processRunner.RunAsync("git", string.Empty, dir, null, timeout,
                cancellationToken: cancellationToken,
                argumentList: new[] { "status", "--porcelain" }, outputEncoding: Encoding.UTF8);
            var markers = new[] { "UU", "AA", "DD", "AU", "UA", "DU", "UD" };
            foreach (var line in status.StandardOutput.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                if (line.Length >= 4 && markers.Contains(line[..2]))
                    conflicts.Add(line[3..].Trim());
            }

            return conflicts.ToList();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return new List<string>();
        }
    }

    // ─────────────── 只读工具 ───────────────

    /// <summary>
    /// 只读 Git 操作统一入口：status/diff/log/show/branch/remote/blame/stash 共用一个工具。
    /// </summary>
    /// <remarks>
    /// 只读子命令参数同质（path/staged/maxCount/reference/includeRemote），合并后模型仍按 op 选取，
    /// 但每轮固定前缀只保留一份工具 schema。写操作不合并，避免参数混用造成误操作。
    /// </remarks>
    /// <param name="op">操作：status / diff / log / show / branch / remote / blame / stash。</param>
    /// <param name="path">限定路径（diff/log/blame 使用）。</param>
    /// <param name="staged">diff 是否查看已暂存差异。</param>
    /// <param name="maxCount">log 最大条数（缺省 20）。</param>
    /// <param name="reference">show 的提交/标签/分支引用（op=show 必填）。</param>
    /// <param name="includeRemote">branch 是否包含远端分支。</param>
    /// <param name="workingDirectory">仓库工作目录（缺省工作区根）。</param>
    /// <param name="timeoutMs">超时毫秒。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    [Description("""
        只读 Git 操作，按 op 分发：
        status=工作区状态；diff=差异（可选 path/staged）；log=提交日志（可选 maxCount/path）；
        show=查看提交（需 reference）；branch=分支列表（includeRemote 含远端）；
        remote=远端列表；blame=逐行追溯（需 path）；stash=暂存列表。
        """)]
    public Task<ToolResult<string>> GitReadAsync(
        string op,
        string? path = null,
        bool? staged = null,
        int? maxCount = null,
        string? reference = null,
        bool? includeRemote = null,
        string? workingDirectory = null,
        int? timeoutMs = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(op))
            return Task.FromResult(ToolResult.Fail<string>(
                "op 必填，可用 status/diff/log/show/branch/remote/blame/stash"));

        switch (op.Trim().ToLowerInvariant())
        {
            case "status":
                return GitStatusAsync(workingDirectory, timeoutMs, cancellationToken);
            case "diff":
                return GitDiffAsync(path, staged, workingDirectory, timeoutMs, cancellationToken);
            case "log":
                return GitLogAsync(maxCount, path, workingDirectory, timeoutMs, cancellationToken);
            case "show":
                if (string.IsNullOrWhiteSpace(reference))
                    return Task.FromResult(ToolResult.Fail<string>("op=show 需要 reference（提交/标签/分支）"));
                return GitShowAsync(reference!, workingDirectory, timeoutMs, cancellationToken);
            case "branch":
                return GitBranchListAsync(includeRemote, workingDirectory, timeoutMs, cancellationToken);
            case "remote":
                return GitRemoteListAsync(workingDirectory, timeoutMs, cancellationToken);
            case "blame":
                if (string.IsNullOrWhiteSpace(path))
                    return Task.FromResult(ToolResult.Fail<string>("op=blame 需要 path（要追溯的文件）"));
                return GitBlameAsync(path!, workingDirectory, timeoutMs, cancellationToken);
            case "stash":
                return GitStashListAsync(workingDirectory, timeoutMs, cancellationToken);
            default:
                return Task.FromResult(ToolResult.Fail<string>(
                    $"不支持的 op：{op}（可用 status/diff/log/show/branch/remote/blame/stash）"));
        }
    }

    /// <summary>显示工作区 git 状态。</summary>
    /// <param name="workingDirectory">仓库工作目录（缺省工作区根）。</param>
    /// <param name="timeoutMs">超时毫秒。</param>
    /// <param name="cancellationToken">取消令牌（按 Esc 中止回合时终止 git 子进程）。</param>
    [Description("显示 git 工作区状态（git status --porcelain=v1 -b）。")]
    public Task<ToolResult<string>> GitStatusAsync(string? workingDirectory = null, int? timeoutMs = null, CancellationToken cancellationToken = default)
        => RunGitAsync(nameof(GitStatusAsync), new[] { "status", "--porcelain=v1", "-b" }, workingDirectory, timeoutMs, false,
            new Dictionary<string, object?> { ["workingDirectory"] = workingDirectory }, cancellationToken: cancellationToken);

    /// <summary>显示差异。</summary>
    /// <param name="path">限定路径。</param>
    /// <param name="staged">是否查看已暂存差异。</param>
    /// <param name="workingDirectory">仓库工作目录。</param>
    /// <param name="timeoutMs">超时毫秒。</param>
    /// <param name="cancellationToken">取消令牌（按 Esc 中止回合时终止 git 子进程）。</param>
    [Description("显示 git 差异（git diff）。staged=true 查看已暂存差异。")]
    public Task<ToolResult<string>> GitDiffAsync(string? path = null, bool? staged = null, string? workingDirectory = null, int? timeoutMs = null, CancellationToken cancellationToken = default)
    {
        var args = new List<string> { "diff" };
        if (staged == true) args.Add("--staged");
        if (!string.IsNullOrWhiteSpace(path)) { args.Add("--"); args.Add(path!); }
        return RunGitAsync(nameof(GitDiffAsync), args, workingDirectory, timeoutMs, false,
            new Dictionary<string, object?> { ["path"] = path, ["workingDirectory"] = workingDirectory }, cancellationToken: cancellationToken);
    }

    /// <summary>显示提交日志。</summary>
    /// <param name="maxCount">最大条数。</param>
    /// <param name="path">限定路径。</param>
    /// <param name="workingDirectory">仓库工作目录。</param>
    /// <param name="timeoutMs">超时毫秒。</param>
    /// <param name="cancellationToken">取消令牌（按 Esc 中止回合时终止 git 子进程）。</param>
    [Description("显示 git 提交日志（git log --oneline）。")]
    public Task<ToolResult<string>> GitLogAsync(int? maxCount = null, string? path = null, string? workingDirectory = null, int? timeoutMs = null, CancellationToken cancellationToken = default)
    {
        var args = new List<string> { "log", "--oneline", "-n", (maxCount ?? 20).ToString() };
        if (!string.IsNullOrWhiteSpace(path)) { args.Add("--"); args.Add(path!); }
        return RunGitAsync(nameof(GitLogAsync), args, workingDirectory, timeoutMs, false,
            new Dictionary<string, object?> { ["path"] = path, ["workingDirectory"] = workingDirectory }, cancellationToken: cancellationToken);
    }

    /// <summary>显示对象内容。</summary>
    /// <param name="reference">提交/标签/分支引用。</param>
    /// <param name="workingDirectory">仓库工作目录。</param>
    /// <param name="timeoutMs">超时毫秒。</param>
    /// <param name="cancellationToken">取消令牌（按 Esc 中止回合时终止 git 子进程）。</param>
    [Description("显示 git 对象内容（git show <reference>）。")]
    public Task<ToolResult<string>> GitShowAsync(string reference, string? workingDirectory = null, int? timeoutMs = null, CancellationToken cancellationToken = default)
    {
        if (RejectOptionLike(nameof(reference), reference) is { } reject) return Task.FromResult(reject);
        return RunGitAsync(nameof(GitShowAsync), new[] { "show", reference }, workingDirectory, timeoutMs, false,
            new Dictionary<string, object?> { ["reference"] = reference, ["workingDirectory"] = workingDirectory }, cancellationToken: cancellationToken);
    }

    /// <summary>列出分支。</summary>
    /// <param name="includeRemote">是否包含远端分支。</param>
    /// <param name="workingDirectory">仓库工作目录。</param>
    /// <param name="timeoutMs">超时毫秒。</param>
    /// <param name="cancellationToken">取消令牌（按 Esc 中止回合时终止 git 子进程）。</param>
    [Description("列出 git 分支（git branch）。includeRemote=true 时包含远端分支。")]
    public Task<ToolResult<string>> GitBranchListAsync(bool? includeRemote = null, string? workingDirectory = null, int? timeoutMs = null, CancellationToken cancellationToken = default)
    {
        var args = new List<string> { "branch" };
        if (includeRemote == true) args.Add("-a");
        return RunGitAsync(nameof(GitBranchListAsync), args, workingDirectory, timeoutMs, false,
            new Dictionary<string, object?> { ["workingDirectory"] = workingDirectory }, cancellationToken: cancellationToken);
    }

    /// <summary>列出远端。</summary>
    /// <param name="workingDirectory">仓库工作目录。</param>
    /// <param name="timeoutMs">超时毫秒。</param>
    /// <param name="cancellationToken">取消令牌（按 Esc 中止回合时终止 git 子进程）。</param>
    [Description("列出 git 远端仓库（git remote -v）。")]
    public Task<ToolResult<string>> GitRemoteListAsync(string? workingDirectory = null, int? timeoutMs = null, CancellationToken cancellationToken = default)
        => RunGitAsync(nameof(GitRemoteListAsync), new[] { "remote", "-v" }, workingDirectory, timeoutMs, false,
            new Dictionary<string, object?> { ["workingDirectory"] = workingDirectory }, cancellationToken: cancellationToken);

    /// <summary>追溯文件逐行提交。</summary>
    /// <param name="path">文件路径。</param>
    /// <param name="workingDirectory">仓库工作目录。</param>
    /// <param name="timeoutMs">超时毫秒。</param>
    /// <param name="cancellationToken">取消令牌（按 Esc 中止回合时终止 git 子进程）。</param>
    [Description("追溯 git 文件逐行提交信息（git blame -- <path>）。")]
    public Task<ToolResult<string>> GitBlameAsync(string path, string? workingDirectory = null, int? timeoutMs = null, CancellationToken cancellationToken = default)
        => RunGitAsync(nameof(GitBlameAsync), new[] { "blame", "--", path }, workingDirectory, timeoutMs, false,
            new Dictionary<string, object?> { ["path"] = path, ["workingDirectory"] = workingDirectory }, cancellationToken: cancellationToken);

    /// <summary>列出暂存。</summary>
    /// <param name="workingDirectory">仓库工作目录。</param>
    /// <param name="timeoutMs">超时毫秒。</param>
    /// <param name="cancellationToken">取消令牌（按 Esc 中止回合时终止 git 子进程）。</param>
    [Description("列出 git 暂存列表（git stash list）。")]
    public Task<ToolResult<string>> GitStashListAsync(string? workingDirectory = null, int? timeoutMs = null, CancellationToken cancellationToken = default)
        => RunGitAsync(nameof(GitStashListAsync), new[] { "stash", "list" }, workingDirectory, timeoutMs, false,
            new Dictionary<string, object?> { ["workingDirectory"] = workingDirectory }, cancellationToken: cancellationToken);

    // ─────────────── 写工具 ───────────────

    /// <summary>暂存文件。</summary>
    /// <param name="paths">要暂存的路径列表。</param>
    /// <param name="workingDirectory">仓库工作目录。</param>
    /// <param name="timeoutMs">超时毫秒。</param>
    /// <param name="cancellationToken">取消令牌（按 Esc 中止回合时终止 git 子进程）。</param>
    [Description("git add 暂存指定路径。paths 为路径数组，传 [\".\"] 暂存全部。")]
    public Task<ToolResult<string>> GitAddAsync(string[] paths, string? workingDirectory = null, int? timeoutMs = null, CancellationToken cancellationToken = default)
    {
        var args = new List<string> { "add", "--" };
        args.AddRange(paths);
        return RunGitAsync(nameof(GitAddAsync), args, workingDirectory, timeoutMs, false,
            new Dictionary<string, object?> { ["paths"] = string.Join(", ", paths), ["workingDirectory"] = workingDirectory }, cancellationToken: cancellationToken);
    }

    /// <summary>提交。</summary>
    /// <param name="message">提交信息。</param>
    /// <param name="all">是否自动暂存已跟踪文件（-a）。</param>
    /// <param name="workingDirectory">仓库工作目录。</param>
    /// <param name="timeoutMs">超时毫秒。</param>
    /// <param name="cancellationToken">取消令牌（按 Esc 中止回合时终止 git 子进程）。</param>
    [Description("git commit 提交。all=true 时自动暂存已跟踪文件。")]
    public Task<ToolResult<string>> GitCommitAsync(string message, bool? all = null, string? workingDirectory = null, int? timeoutMs = null, CancellationToken cancellationToken = default)
    {
        var args = new List<string> { "commit", "-m", message };
        if (all == true) args.Add("--all");
        return RunGitAsync(nameof(GitCommitAsync), args, workingDirectory, timeoutMs, false,
            new Dictionary<string, object?> { ["message"] = message, ["workingDirectory"] = workingDirectory }, cancellationToken: cancellationToken);
    }

    /// <summary>检出。</summary>
    /// <param name="target">目标分支/提交。</param>
    /// <param name="createBranch">是否创建并切换（-b）。</param>
    /// <param name="workingDirectory">仓库工作目录。</param>
    /// <param name="timeoutMs">超时毫秒。</param>
    /// <param name="cancellationToken">取消令牌（按 Esc 中止回合时终止 git 子进程）。</param>
    [Description("git checkout 检出目标。createBranch=true 时创建并切换（-b）。")]
    public Task<ToolResult<string>> GitCheckoutAsync(string target, bool? createBranch = null, string? workingDirectory = null, int? timeoutMs = null, CancellationToken cancellationToken = default)
    {
        if (RejectOptionLike(nameof(target), target) is { } reject) return Task.FromResult(reject);
        var args = new List<string> { "checkout" };
        if (createBranch == true) args.Add("-b");
        args.Add(target);
        return RunGitAsync(nameof(GitCheckoutAsync), args, workingDirectory, timeoutMs, false,
            new Dictionary<string, object?> { ["target"] = target, ["workingDirectory"] = workingDirectory }, cancellationToken: cancellationToken);
    }

    /// <summary>切换。</summary>
    /// <param name="target">目标分支。</param>
    /// <param name="createBranch">是否创建并切换（-c）。</param>
    /// <param name="workingDirectory">仓库工作目录。</param>
    /// <param name="timeoutMs">超时毫秒。</param>
    /// <param name="cancellationToken">取消令牌（按 Esc 中止回合时终止 git 子进程）。</param>
    [Description("git switch 切换分支。createBranch=true 时创建并切换（-c）。")]
    public Task<ToolResult<string>> GitSwitchAsync(string target, bool? createBranch = null, string? workingDirectory = null, int? timeoutMs = null, CancellationToken cancellationToken = default)
    {
        if (RejectOptionLike(nameof(target), target) is { } reject) return Task.FromResult(reject);
        var args = new List<string> { "switch" };
        if (createBranch == true) args.Add("-c");
        args.Add(target);
        return RunGitAsync(nameof(GitSwitchAsync), args, workingDirectory, timeoutMs, false,
            new Dictionary<string, object?> { ["target"] = target, ["workingDirectory"] = workingDirectory }, cancellationToken: cancellationToken);
    }

    /// <summary>创建分支。</summary>
    /// <param name="name">分支名。</param>
    /// <param name="workingDirectory">仓库工作目录。</param>
    /// <param name="timeoutMs">超时毫秒。</param>
    /// <param name="cancellationToken">取消令牌（按 Esc 中止回合时终止 git 子进程）。</param>
    [Description("git branch 创建分支（不切换）。")]
    public Task<ToolResult<string>> GitBranchCreateAsync(string name, string? workingDirectory = null, int? timeoutMs = null, CancellationToken cancellationToken = default)
    {
        if (RejectOptionLike(nameof(name), name) is { } reject) return Task.FromResult(reject);
        return RunGitAsync(nameof(GitBranchCreateAsync), new[] { "branch", name }, workingDirectory, timeoutMs, false,
            new Dictionary<string, object?> { ["name"] = name, ["workingDirectory"] = workingDirectory }, cancellationToken: cancellationToken);
    }

    /// <summary>拣选提交。</summary>
    /// <param name="commits">提交引用列表。</param>
    /// <param name="workingDirectory">仓库工作目录。</param>
    /// <param name="timeoutMs">超时毫秒。</param>
    /// <param name="cancellationToken">取消令牌（按 Esc 中止回合时终止 git 子进程）。</param>
    [Description("git cherry-pick 拣选提交。commits 为提交引用数组。")]
    public Task<ToolResult<string>> GitCherryPickAsync(string[] commits, string? workingDirectory = null, int? timeoutMs = null, CancellationToken cancellationToken = default)
    {
        foreach (var commit in commits)
            if (RejectOptionLike("commits", commit) is { } reject) return Task.FromResult(reject);
        var args = new List<string> { "cherry-pick" };
        args.AddRange(commits);
        return RunGitAsync(nameof(GitCherryPickAsync), args, workingDirectory, timeoutMs, true,
            new Dictionary<string, object?> { ["commits"] = string.Join(", ", commits), ["workingDirectory"] = workingDirectory }, cancellationToken: cancellationToken);
    }

    /// <summary>回滚提交。</summary>
    /// <param name="commits">提交引用列表。</param>
    /// <param name="noCommit">是否不自动提交（--no-commit）。</param>
    /// <param name="workingDirectory">仓库工作目录。</param>
    /// <param name="timeoutMs">超时毫秒。</param>
    /// <param name="cancellationToken">取消令牌（按 Esc 中止回合时终止 git 子进程）。</param>
    [Description("git revert 回滚提交。commits 为提交引用数组。")]
    public Task<ToolResult<string>> GitRevertAsync(string[] commits, bool? noCommit = null, string? workingDirectory = null, int? timeoutMs = null, CancellationToken cancellationToken = default)
    {
        foreach (var commit in commits)
            if (RejectOptionLike("commits", commit) is { } reject) return Task.FromResult(reject);
        var args = new List<string> { "revert" };
        if (noCommit == true) args.Add("--no-commit");
        args.AddRange(commits);
        return RunGitAsync(nameof(GitRevertAsync), args, workingDirectory, timeoutMs, true,
            new Dictionary<string, object?> { ["commits"] = string.Join(", ", commits), ["workingDirectory"] = workingDirectory }, cancellationToken: cancellationToken);
    }

    /// <summary>恢复文件。</summary>
    /// <param name="paths">要恢复的路径列表。</param>
    /// <param name="staged">是否从暂存恢复（--staged）。</param>
    /// <param name="workingDirectory">仓库工作目录。</param>
    /// <param name="timeoutMs">超时毫秒。</param>
    /// <param name="cancellationToken">取消令牌（按 Esc 中止回合时终止 git 子进程）。</param>
    [Description("git restore 恢复文件。staged=true 时从暂存恢复（--staged）。")]
    public Task<ToolResult<string>> GitRestoreAsync(string[] paths, bool? staged = null, string? workingDirectory = null, int? timeoutMs = null, CancellationToken cancellationToken = default)
    {
        var args = new List<string> { "restore" };
        if (staged == true) args.Add("--staged");
        args.Add("--");
        args.AddRange(paths);
        return RunGitAsync(nameof(GitRestoreAsync), args, workingDirectory, timeoutMs, false,
            new Dictionary<string, object?> { ["paths"] = string.Join(", ", paths), ["workingDirectory"] = workingDirectory }, cancellationToken: cancellationToken);
    }

    /// <summary>合并。</summary>
    /// <param name="reference">要合并的引用。</param>
    /// <param name="noCommit">是否不自动提交（--no-commit）。</param>
    /// <param name="workingDirectory">仓库工作目录。</param>
    /// <param name="timeoutMs">超时毫秒。</param>
    /// <param name="cancellationToken">取消令牌（按 Esc 中止回合时终止 git 子进程）。</param>
    [Description("git merge 合并引用。冲突时返回需人工解决的文件清单。")]
    public Task<ToolResult<string>> GitMergeAsync(string reference, bool? noCommit = null, string? workingDirectory = null, int? timeoutMs = null, CancellationToken cancellationToken = default)
    {
        if (RejectOptionLike(nameof(reference), reference) is { } reject) return Task.FromResult(reject);
        var args = new List<string> { "merge" };
        if (noCommit == true) args.Add("--no-commit");
        args.Add(reference);
        return RunGitAsync(nameof(GitMergeAsync), args, workingDirectory, timeoutMs, true,
            new Dictionary<string, object?> { ["reference"] = reference, ["workingDirectory"] = workingDirectory }, cancellationToken: cancellationToken);
    }

    /// <summary>暂存操作。</summary>
    /// <param name="action">动作：push/pop/apply/list/drop。</param>
    /// <param name="message">push 时的说明。</param>
    /// <param name="workingDirectory">仓库工作目录。</param>
    /// <param name="timeoutMs">超时毫秒。</param>
    /// <param name="cancellationToken">取消令牌（按 Esc 中止回合时终止 git 子进程）。</param>
    [Description("git stash 管理暂存。action 取 push/pop/apply/list/drop，缺省 push。")]
    public Task<ToolResult<string>> GitStashAsync(string? action = null, string? message = null, string? workingDirectory = null, int? timeoutMs = null, CancellationToken cancellationToken = default)
    {
        var verb = string.IsNullOrWhiteSpace(action) ? "push" : action!.Trim().ToLowerInvariant();
        if (verb is not ("push" or "pop" or "apply" or "list" or "drop"))
            return Task.FromResult(ToolResult.Fail<string>($"不支持的 stash action：{action}（可用 push/pop/apply/list/drop）"));
        var args = new List<string> { "stash", verb };
        if (verb == "push" && !string.IsNullOrWhiteSpace(message)) { args.Add("-m"); args.Add(message!); }
        var detect = verb is "pop" or "apply";
        return RunGitAsync(nameof(GitStashAsync), args, workingDirectory, timeoutMs, detect,
            new Dictionary<string, object?> { ["action"] = action, ["workingDirectory"] = workingDirectory }, cancellationToken: cancellationToken);
    }

    /// <summary>初始化仓库。</summary>
    /// <param name="defaultBranch">初始分支名。</param>
    /// <param name="workingDirectory">仓库工作目录。</param>
    /// <param name="timeoutMs">超时毫秒。</param>
    /// <param name="cancellationToken">取消令牌（按 Esc 中止回合时终止 git 子进程）。</param>
    [Description("git init 初始化仓库。defaultBranch 指定初始分支名。")]
    public Task<ToolResult<string>> GitInitAsync(string? defaultBranch = null, string? workingDirectory = null, int? timeoutMs = null, CancellationToken cancellationToken = default)
    {
        var args = new List<string> { "init" };
        if (!string.IsNullOrWhiteSpace(defaultBranch)) { args.Add("-b"); args.Add(defaultBranch!); }
        return RunGitAsync(nameof(GitInitAsync), args, workingDirectory, timeoutMs, false,
            new Dictionary<string, object?> { ["workingDirectory"] = workingDirectory }, cancellationToken: cancellationToken);
    }

    /// <summary>克隆仓库。</summary>
    /// <param name="url">远端地址。</param>
    /// <param name="branch">分支或标签（对应 git clone -b，可选）。</param>
    /// <param name="directory">目标目录。</param>
    /// <param name="workingDirectory">执行目录。</param>
    /// <param name="timeoutMs">超时毫秒。</param>
    /// <param name="cancellationToken">取消令牌（按 Esc 中止回合时终止 git 子进程）。</param>
    [Description("git clone 克隆远端仓库。branch 指定分支或标签（对应 -b，可选）。")]
    public Task<ToolResult<string>> GitCloneAsync(string url, string? branch = null, string? directory = null, string? workingDirectory = null, int? timeoutMs = null, CancellationToken cancellationToken = default)
    {
        if (RejectOptionLike(nameof(url), url) is { } reject) return Task.FromResult(reject);
        if (RejectOptionLike(nameof(branch), branch) is { } rejectBranch) return Task.FromResult(rejectBranch);
        if (RejectOptionLike(nameof(directory), directory) is { } rejectDirectory) return Task.FromResult(rejectDirectory);
        var baseDir = ResolveWorkingDirectory(workingDirectory) ?? Directory.GetCurrentDirectory();
        var target = string.IsNullOrWhiteSpace(directory) ? baseDir : Path.GetFullPath(directory!, baseDir);

        var args = new List<string> { "clone" };
        if (!string.IsNullOrWhiteSpace(branch)) { args.Add("-b"); args.Add(branch!); }
        args.Add(url);
        if (!string.IsNullOrWhiteSpace(directory)) args.Add(directory!);
        return RunGitAsync(nameof(GitCloneAsync), args, workingDirectory, timeoutMs, false,
            new Dictionary<string, object?> { ["url"] = url, ["branch"] = branch, ["directory"] = target, ["workingDirectory"] = workingDirectory },
            confirmPath: target, cancellationToken: cancellationToken, remote: url);
    }

    /// <summary>抓取远端。</summary>
    /// <param name="remote">远端名。</param>
    /// <param name="prune">是否清理已删除的远端分支（--prune）。</param>
    /// <param name="workingDirectory">仓库工作目录。</param>
    /// <param name="timeoutMs">超时毫秒。</param>
    /// <param name="cancellationToken">取消令牌（按 Esc 中止回合时终止 git 子进程）。</param>
    [Description("git fetch 抓取远端更新。")]
    public Task<ToolResult<string>> GitFetchAsync(string? remote = null, bool? prune = null, string? workingDirectory = null, int? timeoutMs = null, CancellationToken cancellationToken = default)
    {
        if (RejectOptionLike(nameof(remote), remote) is { } reject) return Task.FromResult(reject);
        var args = new List<string> { "fetch" };
        if (!string.IsNullOrWhiteSpace(remote)) args.Add(remote!);
        if (prune == true) args.Add("--prune");
        return RunGitAsync(nameof(GitFetchAsync), args, workingDirectory, timeoutMs, false,
            new Dictionary<string, object?> { ["remote"] = remote, ["workingDirectory"] = workingDirectory }, cancellationToken: cancellationToken, remote: remote);
    }

    /// <summary>拉取。</summary>
    /// <param name="remote">远端名。</param>
    /// <param name="branch">分支名。</param>
    /// <param name="rebase">是否使用 rebase（--rebase）。</param>
    /// <param name="workingDirectory">仓库工作目录。</param>
    /// <param name="timeoutMs">超时毫秒。</param>
    /// <param name="cancellationToken">取消令牌（按 Esc 中止回合时终止 git 子进程）。</param>
    [Description("git pull 拉取远端更新。冲突时返回需人工解决的文件清单。")]
    public Task<ToolResult<string>> GitPullAsync(string? remote = null, string? branch = null, bool? rebase = null, string? workingDirectory = null, int? timeoutMs = null, CancellationToken cancellationToken = default)
    {
        if (RejectOptionLike(nameof(remote), remote) is { } reject) return Task.FromResult(reject);
        if (RejectOptionLike(nameof(branch), branch) is { } rejectBranch) return Task.FromResult(rejectBranch);
        var args = new List<string> { "pull" };
        if (rebase == true) args.Add("--rebase");
        if (!string.IsNullOrWhiteSpace(remote)) args.Add(remote!);
        if (!string.IsNullOrWhiteSpace(branch)) args.Add(branch!);
        return RunGitAsync(nameof(GitPullAsync), args, workingDirectory, timeoutMs, true,
            new Dictionary<string, object?> { ["remote"] = remote, ["workingDirectory"] = workingDirectory }, cancellationToken: cancellationToken, remote: remote);
    }

    /// <summary>推送。</summary>
    /// <param name="remote">远端名。</param>
    /// <param name="branch">分支名。</param>
    /// <param name="setUpstream">是否设置上游（-u）。</param>
    /// <param name="workingDirectory">仓库工作目录。</param>
    /// <param name="timeoutMs">超时毫秒。</param>
    /// <param name="cancellationToken">取消令牌（按 Esc 中止回合时终止 git 子进程）。</param>
    [Description("git push 推送。setUpstream=true 时设置上游（-u）。")]
    public Task<ToolResult<string>> GitPushAsync(string? remote = null, string? branch = null, bool? setUpstream = null, string? workingDirectory = null, int? timeoutMs = null, CancellationToken cancellationToken = default)
    {
        if (RejectOptionLike(nameof(remote), remote) is { } reject) return Task.FromResult(reject);
        if (RejectOptionLike(nameof(branch), branch) is { } rejectBranch) return Task.FromResult(rejectBranch);
        var args = new List<string> { "push" };
        if (setUpstream == true) args.Add("-u");
        if (!string.IsNullOrWhiteSpace(remote)) args.Add(remote!);
        if (!string.IsNullOrWhiteSpace(branch)) args.Add(branch!);
        return RunGitAsync(nameof(GitPushAsync), args, workingDirectory, timeoutMs, false,
            new Dictionary<string, object?> { ["remote"] = remote, ["workingDirectory"] = workingDirectory }, cancellationToken: cancellationToken, remote: remote);
    }

    /// <summary>重置。</summary>
    /// <param name="mode">模式：soft/mixed/hard。</param>
    /// <param name="target">目标引用。</param>
    /// <param name="workingDirectory">仓库工作目录。</param>
    /// <param name="timeoutMs">超时毫秒。</param>
    /// <param name="cancellationToken">取消令牌（按 Esc 中止回合时终止 git 子进程）。</param>
    [Description("git reset 重置。mode 取 soft/mixed/hard/keep/merge，缺省 mixed。")]
    public Task<ToolResult<string>> GitResetAsync(string? mode = null, string? target = null, string? workingDirectory = null, int? timeoutMs = null, CancellationToken cancellationToken = default)
    {
        if (RejectOptionLike(nameof(target), target) is { } reject) return Task.FromResult(reject);
        var args = new List<string> { "reset" };
        if (!string.IsNullOrWhiteSpace(mode))
        {
            var normalizedMode = mode!.Trim().ToLowerInvariant();
            if (normalizedMode is not ("soft" or "mixed" or "hard" or "keep" or "merge"))
                return Task.FromResult(ToolResult.Fail<string>($"不支持的 reset mode：{mode}（可用 soft/mixed/hard/keep/merge）。"));
            args.Add("--" + normalizedMode);
        }
        if (!string.IsNullOrWhiteSpace(target)) args.Add(target!);
        return RunGitAsync(nameof(GitResetAsync), args, workingDirectory, timeoutMs, false,
            new Dictionary<string, object?> { ["mode"] = mode, ["target"] = target, ["workingDirectory"] = workingDirectory }, cancellationToken: cancellationToken);
    }

    /// <summary>变基。</summary>
    /// <param name="upstream">上游引用。</param>
    /// <param name="interactive">是否交互式（-i）。</param>
    /// <param name="workingDirectory">仓库工作目录。</param>
    /// <param name="timeoutMs">超时毫秒。</param>
    /// <param name="cancellationToken">取消令牌（按 Esc 中止回合时终止 git 子进程）。</param>
    [Description("git rebase 变基到 upstream。冲突时返回需人工解决的文件清单。注意 -i 交互式在非交互进程下不可用。")]
    public Task<ToolResult<string>> GitRebaseAsync(string upstream, bool? interactive = null, string? workingDirectory = null, int? timeoutMs = null, CancellationToken cancellationToken = default)
    {
        if (RejectOptionLike(nameof(upstream), upstream) is { } reject) return Task.FromResult(reject);
        if (interactive == true)
            return Task.FromResult(ToolResult.Fail<string>(
                "交互式变基（-i）在非交互进程下会挂起，已拒绝执行；如需交互式改写历史请在终端手动运行 git rebase -i。"));
        var args = new List<string> { "rebase" };
        args.Add(upstream);
        return RunGitAsync(nameof(GitRebaseAsync), args, workingDirectory, timeoutMs, true,
            new Dictionary<string, object?> { ["upstream"] = upstream, ["workingDirectory"] = workingDirectory }, cancellationToken: cancellationToken);
    }

    /// <summary>清理未跟踪文件。</summary>
    /// <param name="dryRun">预演（-n），缺省 true 更安全。</param>
    /// <param name="directories">是否包含目录（-d）。</param>
    /// <param name="force">是否强制（-f）。</param>
    /// <param name="workingDirectory">仓库工作目录。</param>
    /// <param name="timeoutMs">超时毫秒。</param>
    /// <param name="cancellationToken">取消令牌（按 Esc 中止回合时终止 git 子进程）。</param>
    [Description("git clean 清理未跟踪文件。dryRun 缺省 true（仅预演）；真正删除需 dryRun=false 且 force=true。")]
    public Task<ToolResult<string>> GitCleanAsync(bool? dryRun = null, bool? directories = null, bool? force = null, string? workingDirectory = null, int? timeoutMs = null, CancellationToken cancellationToken = default)
    {
        var isDryRun = dryRun ?? true;
        if (!isDryRun && force != true)
            return Task.FromResult(ToolResult.Fail<string>("真正删除未跟踪文件需 dryRun=false 且 force=true；已默认预演，未执行删除。"));

        var args = new List<string> { "clean" };
        args.Add(isDryRun ? "-n" : "-f");
        if (directories == true) args.Add("-d");
        return RunGitAsync(nameof(GitCleanAsync), args, workingDirectory, timeoutMs, false,
            new Dictionary<string, object?> { ["dryRun"] = isDryRun, ["directories"] = directories, ["force"] = force, ["workingDirectory"] = workingDirectory }, cancellationToken: cancellationToken);
    }
}
