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
*命名空间：LuBan.AIAgent.Tools.FileSystem
*文件名： FileSystemToolPlugin
*版本号： V1.0.0.0
*唯一标识：9e92b095-1784-4d60-b9c4-64d23145481d
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/7/31
*描述：文件系统工具插件
*
*=================================================
*修改标记
*修改时间：2026/7/31
*修改人： yswenli
*版本号： V1.0.0.0
*描述：文件系统工具插件
*
*****************************************************************************/
namespace LuBan.AIAgent.Tools.FileSystem;

/// <summary>
/// 文件系统工具插件
/// </summary>
public class FileSystemToolPlugin : ILuBanToolPlugin
{
    private readonly FileSystemToolOptions _options;
    private readonly ISessionContext? _sessionContext;

    /// <summary>
    /// 创建 FileSystemToolPlugin 实例
    /// </summary>
    /// <param name="options">配置选项</param>
    /// <param name="sessionContext">会话上下文（提供有效根，按会话隔离；可为 null）</param>
    public FileSystemToolPlugin(IOptions<LuBanAgentOptions> options, ISessionContext? sessionContext = null)
    {
        _options = options.Value.Tools.FileSystem;
        _sessionContext = sessionContext;
    }

    /// <summary>
    /// 工具分组名称
    /// </summary>
    public string GroupName => "filesystem";

    /// <summary>
    /// 工具分组描述
    /// </summary>
    public string? Description => "文件系统操作工具，支持读取、写入、搜索文件等操作";

    /// <summary>
    /// 获取工具函数列表
    /// </summary>
    /// <param name="sp">服务提供者</param>
    /// <returns>工具函数列表</returns>
    public IReadOnlyList<AIFunction> GetTools(DiContainer sp, ToolGroupOptions? toolsOptions = null)
    {
        var confirmationService = sp.GetRequiredService<IToolConfirmationService>();
        var options = sp.GetService<IOptions<LuBanAgentOptions>>();
        Func<string?> workspaceRootProvider = () => _sessionContext?.EffectiveRoot ?? options?.Value.WorkspaceRoot;
        // 根目录提供器同时交给工具组：BatchEdit 的 path 是嵌套在数组元素里的参数，
        // 绑定层（AIFunctionFactoryHelper）只锚定顶层 path/rootPath，嵌套路径必须由工具自己解析。
        var toolGroup = new FileSystemToolGroup(confirmationService, _options, workspaceRootProvider);
        // 所有文件工具都接工作区根 provider：模型给出的相对路径（含 "."）一律锚定到工作区根，
        // 避免按进程 CWD 解析（GUI 宿主常为 bin 输出目录）导致"工作区里的文件都查不出来"。
        // 其中只有"只读发现类"工具允许在漏传路径时以工作区根兜底（fallback=true）；
        // 面向具体文件/目录的读写删改工具 fallback=false——漏传 path 不得被静默替换成工作区根，
        // 否则产生"路径被误识别为目录""返回工作区统计"等误导结果，缺参由 RequiredArgumentGuardAIFunction 统一提示。
        // 对外工具名（AIFunction.Name）对齐通用 agent 工具集命名（Read/Write/Edit/MultiEdit/LS/Glob 等），
        // 便于外部技能/规则文档按通用名书写；C# 方法名保持不变——确认判定与事件帧的 toolName 仍走方法名。
        return new List<AIFunction>
        {
            AIFunctionFactoryHelper.Create(toolGroup, nameof(FileSystemToolGroup.ReadFileAsync), workspaceRootProvider, name: "Read", fallbackToWorkspaceRootWhenMissing: false),
            AIFunctionFactoryHelper.Create(toolGroup, nameof(FileSystemToolGroup.ReadSpreadsheetAsync), workspaceRootProvider, fallbackToWorkspaceRootWhenMissing: false),
            AIFunctionFactoryHelper.Create(toolGroup, nameof(FileSystemToolGroup.WriteFileAsync), workspaceRootProvider, name: "Write", fallbackToWorkspaceRootWhenMissing: false),
            AIFunctionFactoryHelper.Create(toolGroup, nameof(FileSystemToolGroup.EditFileAsync), workspaceRootProvider, name: "Edit", fallbackToWorkspaceRootWhenMissing: false),
            AIFunctionFactoryHelper.Create(toolGroup, nameof(FileSystemToolGroup.MultiEditFileAsync), workspaceRootProvider, name: "MultiEdit", fallbackToWorkspaceRootWhenMissing: false),
            AIFunctionFactoryHelper.Create(toolGroup, nameof(FileSystemToolGroup.BatchEditFilesAsync), workspaceRootProvider, name: "BatchEdit", fallbackToWorkspaceRootWhenMissing: false),
            AIFunctionFactoryHelper.Create(toolGroup, nameof(FileSystemToolGroup.ListDirectoryAsync), workspaceRootProvider, name: "LS"),
            AIFunctionFactoryHelper.Create(toolGroup, nameof(FileSystemToolGroup.GetWorkspaceOverviewAsync), workspaceRootProvider),
            AIFunctionFactoryHelper.Create(toolGroup, nameof(FileSystemToolGroup.DeleteFileAsync), workspaceRootProvider, fallbackToWorkspaceRootWhenMissing: false),
            AIFunctionFactoryHelper.Create(toolGroup, nameof(FileSystemToolGroup.DeleteDirectoryAsync), workspaceRootProvider, fallbackToWorkspaceRootWhenMissing: false),
            AIFunctionFactoryHelper.Create(toolGroup, nameof(FileSystemToolGroup.SearchFilesAsync), workspaceRootProvider, name: "Glob"),
            AIFunctionFactoryHelper.Create(toolGroup, nameof(FileSystemToolGroup.GrepAsync), workspaceRootProvider),
            AIFunctionFactoryHelper.Create(toolGroup, nameof(FileSystemToolGroup.CreateDirectoryAsync), workspaceRootProvider, fallbackToWorkspaceRootWhenMissing: false),
            AIFunctionFactoryHelper.Create(toolGroup, nameof(FileSystemToolGroup.CopyFileAsync), workspaceRootProvider, fallbackToWorkspaceRootWhenMissing: false),
            AIFunctionFactoryHelper.Create(toolGroup, nameof(FileSystemToolGroup.MoveFileAsync), workspaceRootProvider, fallbackToWorkspaceRootWhenMissing: false),
            AIFunctionFactoryHelper.Create(toolGroup, nameof(FileSystemToolGroup.GetFileInfoAsync), workspaceRootProvider, fallbackToWorkspaceRootWhenMissing: false)
        };
    }

    /// <summary>
    /// 判断插件是否启用
    /// </summary>
    /// <param name="options">配置选项</param>
    /// <returns>是否启用</returns>
    public bool IsEnabled(LuBanAgentOptions options) => options.Tools.FileSystem.Enabled;
}

/// <summary>
/// 文件系统工具分组
/// </summary>
public class FileSystemToolGroup
{
    private readonly IToolConfirmationService _confirmationService;
    private readonly FileSystemToolOptions? _options;
    private readonly Func<string?>? _workspaceRootProvider;

    /// <summary>
    /// 创建 FileSystemToolGroup 实例
    /// </summary>
    /// <param name="confirmationService">工具调用确认服务</param>
    /// <param name="options">读取预算配置（可空，空则用内置默认）</param>
    /// <param name="workspaceRootProvider">
    /// 工作区根目录提供器（可空）。仅用于<b>嵌套路径参数</b>（如 BatchEdit 的 <c>edits[].path</c>）：
    /// 顶层 path/rootPath 由 <see cref="AIFunctionFactoryHelper"/> 的绑定层锚定，嵌套参数拿不到这层保护。
    /// </param>
    public FileSystemToolGroup(
        IToolConfirmationService confirmationService,
        FileSystemToolOptions? options = null,
        Func<string?>? workspaceRootProvider = null)
    {
        _confirmationService = confirmationService;
        _options = options;
        _workspaceRootProvider = workspaceRootProvider;
    }

    /// <summary>
    /// 把工具参数里的路径解析为绝对路径：相对路径按工作区根锚定，绝对路径原样返回。
    /// </summary>
    /// <param name="path">模型给出的路径。</param>
    /// <returns>解析后的路径；无工作区根或解析失败时原样返回，交由工具原有错误处理。</returns>
    private string ResolveNestedPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return path;

        try
        {
            if (Path.IsPathFullyQualified(path)) return path;

            var root = _workspaceRootProvider?.Invoke();
            return string.IsNullOrWhiteSpace(root) ? path : Path.GetFullPath(Path.Combine(root, path));
        }
        catch
        {
            return path;
        }
    }

    /// <summary>
    /// 统一的确认前置检查。返回非 null 表示调用方应立即把该结果返回给 LLM：
    /// Plan 模式下返回"已记录计划、未执行"，被拒绝时返回"用户取消"，两者语义不可混用。
    /// </summary>
    /// <param name="toolName">工具名称。</param>
    /// <param name="path">操作目标路径。</param>
    /// <param name="arguments">工具参数。</param>
    /// <returns>允许执行时返回 null，否则返回应直接回给 LLM 的结果。</returns>
    private async Task<ToolResult<string>?> ConfirmOrBlockAsync(
        string toolName, string path, Dictionary<string, object?> arguments)
    {
        var outcome = await _confirmationService.EvaluateAsync(toolName, path, arguments)
            .ConfigureAwait(false);

        return outcome switch
        {
            EnumConfirmationOutcome.Allowed => null,
            EnumConfirmationOutcome.Planned => ToolResult.Plan<string>(),
            _ => ToolResult.Denied<string>()
        };
    }

    /// <summary>
    /// 生成「传入的是目录、但该工具需要文件」的可操作提示，
    /// 避免模型把目录当文件反复重试（历史上曾因「未找到文件」误导导致死循环）。
    /// </summary>
    /// <param name="path">传入的目录路径。</param>
    /// <param name="requirement">该工具对路径的要求描述。</param>
    private static string DirectoryPathMessage(string path, string requirement)
        => $"路径是目录: {path}。{requirement}，请改为传入目录下的具体文件（可用 LS 查看目录内容）。";

    private static readonly HashSet<string> BinaryFileExtensions = BinaryFileTypes.Extensions;

    private static readonly HashSet<string> ExcludedDirectoryNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ".git", "node_modules", "target", "bin", "obj", "dist", "build",
        ".idea", ".vs", ".vscode", "__pycache__", ".gradle",
        // 产物目录：命中它们只会把打包产物（单行压缩的 JS）灌进结果，
        // 真机上一次 Grep 被 wwwroot 淹没后模型只能重来一遍
        "wwwroot", "publish", "out", "coverage", "TestResults", ".next", ".nuxt", ".turbo"
    };

    private static readonly HashSet<string> KeyFileNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "pom.xml", "package.json", "build.gradle", "build.gradle.kts",
        "Cargo.toml", "go.mod", "requirements.txt", "pyproject.toml",
        "appsettings.json", "web.config", "app.config",
        "application.yml", "application.yaml", "application.properties",
        "readme.md", "readme.en.md", "readme.txt", "agents.md",
        ".gitignore", "dockerfile", "docker-compose.yml",
        "makefile", "cmakelists.txt"
    };

    private static IEnumerable<string> EnumerateFilesSafe(string rootPath, CancellationToken cancellationToken = default)
        => EnumerateFilesSafeCore(rootPath, cancellationToken, onExcludedDirectory: null);

    /// <summary>
    /// 与 <see cref="EnumerateFilesSafe"/> 相同，额外在跳过产物/依赖目录时回调，
    /// 让 Grep 能把「跳过多少目录」如实告知模型。
    /// </summary>
    private static IEnumerable<string> EnumerateFilesSafeCore(
        string rootPath, CancellationToken cancellationToken, Action? onExcludedDirectory)
    {
        // 根路径本身是文件时直接返回它。模型经常把「文件路径」传给「搜索根目录」，
        // 而 Directory.EnumerateFiles(文件) 会抛 IOException「参数错误」，导致整轮搜索直接失败
        // （历史现象：日志里 搜索内容异常：IO 错误，参数是 .java 文件路径，模型据此误判环境不可用）。
        if (File.Exists(rootPath))
        {
            yield return rootPath;
            yield break;
        }

        var dirs = new Queue<string>();
        dirs.Enqueue(rootPath);

        while (dirs.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var current = dirs.Dequeue();

            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(current);
            }
            catch (UnauthorizedAccessException ex)
            {
                Logger.Debug("目录遍历跳过：权限不足", ex, current);
                continue;
            }
            catch (DirectoryNotFoundException ex)
            {
                Logger.Debug("目录遍历跳过：目录不存在", ex, current);
                continue;
            }

            // 物化当前目录的文件列表（在 try 内完成枚举，避免迭代器 yield 与 catch 冲突 CS1626）；
            // 单个文件枚举失败（超长路径/中文路径/重解析点）仅跳过该目录，不中断整轮搜索。
            List<string>? fileList;
            try
            {
                fileList = new List<string>(files);
            }
            catch (UnauthorizedAccessException ex)
            {
                Logger.Debug("文件枚举跳过：权限不足", ex, current);
                fileList = null;
            }
            catch (IOException ex)
            {
                Logger.Debug("文件枚举跳过：IO 错误", ex, current);
                fileList = null;
            }

            if (fileList is not null)
            {
                foreach (var file in fileList)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    yield return file;
                }
            }

            // 子目录同样在 try 内物化：EnumerateDirectories 是惰性枚举，
            // 只 catch 创建枚举器会把"迭代中途才抛错"（超长路径/重解析点/中文路径）漏到 foreach 外，
            // 一处坏目录就让整轮搜索整体失败。
            List<string> subDirList;
            try
            {
                subDirList = new List<string>(Directory.EnumerateDirectories(current));
            }
            catch (UnauthorizedAccessException ex)
            {
                Logger.Debug("子目录遍历跳过：权限不足", ex, current);
                continue;
            }
            catch (DirectoryNotFoundException ex)
            {
                Logger.Debug("子目录遍历跳过：目录不存在", ex, current);
                continue;
            }
            catch (IOException ex)
            {
                Logger.Debug("子目录遍历跳过：IO 错误", ex, current);
                continue;
            }

            foreach (var subDir in subDirList)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var name = Path.GetFileName(subDir);
                if (!ExcludedDirectoryNames.Contains(name))
                {
                    dirs.Enqueue(subDir);
                }
                else
                {
                    // 跳过产物/依赖目录要能被调用方计数并告知模型，否则「搜不到」会被误判成「不存在」
                    onExcludedDirectory?.Invoke();
                }
            }
        }
    }

    private static class GlobMatcher
    {
        /// <summary>
        /// 用已编译的通配正则判断路径是否命中；按需只比对文件名或比对工作区相对路径。
        /// </summary>
        /// <param name="path">待判断的文件绝对路径。</param>
        /// <param name="regex">由 glob 模式编译出的正则。</param>
        /// <param name="rootPath">工作区根路径，用于计算相对路径。</param>
        /// <param name="matchFullPath">为 true 时比对相对路径，否则只比对文件名。</param>
        /// <returns>命中返回 true。</returns>
        public static bool IsMatch(string path, Regex regex, string rootPath, bool matchFullPath)
        {
            if (!matchFullPath)
            {
                var fileName = Path.GetFileName(path);
                return regex.IsMatch(fileName);
            }

            var relativePath = Path.GetRelativePath(rootPath, path).Replace('\\', '/');
            return regex.IsMatch(relativePath);
        }

        /// <summary>
        /// 把 glob 模式编译为忽略大小写的正则，<c>*</c> 不跨目录、<c>**</c> 跨目录。
        /// </summary>
        /// <param name="pattern">glob 模式文本。</param>
        /// <returns>可用于路径匹配的已编译正则。</returns>
        public static Regex CompileGlobPattern(string pattern)
        {
            var regexPattern = GlobToRegex(pattern);
            return new Regex(regexPattern, RegexOptions.IgnoreCase | RegexOptions.Compiled);
        }

        /// <summary>
        /// 判断模式是否只描述文件名而不含任何路径分隔符。
        /// </summary>
        /// <param name="pattern">glob 模式文本。</param>
        /// <returns>不含路径分隔符时返回 true。</returns>
        public static bool IsFileNameOnly(string pattern)
            => !pattern.Contains('/') && !pattern.Contains('\\');

        private static string GlobToRegex(string glob)
        {
            var regex = new StringBuilder("^");
            for (int i = 0; i < glob.Length; i++)
            {
                var c = glob[i];
                switch (c)
                {
                    case '*':
                        if (i + 1 < glob.Length && glob[i + 1] == '*')
                        {
                            regex.Append(".*");
                            i++;
                            if (i + 1 < glob.Length && (glob[i + 1] == '/' || glob[i + 1] == '\\'))
                                i++;
                        }
                        else
                        {
                            regex.Append("[^/\\\\]*");
                        }
                        break;
                    case '?':
                        regex.Append("[^/\\\\]");
                        break;
                    case '.':
                    case '+':
                    case '(':
                    case ')':
                    case '[':
                    case ']':
                    case '{':
                    case '}':
                    case '^':
                    case '$':
                    case '|':
                        regex.Append('\\');
                        regex.Append(c);
                        break;
                    case '\\':
                    case '/':
                        regex.Append("[/\\\\]");
                        break;
                    default:
                        regex.Append(c);
                        break;
                }
            }
            regex.Append("$");
            return regex.ToString();
        }
    }

    /// <summary>
    /// 读取文本文件内容（支持按行分页）
    /// </summary>
    /// <param name="path">文件路径</param>
    /// <param name="offset">起始行号（从 1 开始）</param>
    /// <param name="limit">本次最多返回的行数</param>
    /// <param name="cancellationToken">取消令牌（用户中止回合时尽快停止长耗时操作）。</param>
    /// <returns>文件内容</returns>
    [Description("读取文本文件内容，支持按行分页（offset/limit）。不传 limit 时按配置默认（默认 800 行）。二进制文件不可用本工具：表格用 ReadSpreadsheet，其它二进制请说明需求。互相独立的读取请在同一条消息里并发发出（一次 3–5 个），不要相邻轮次逐个调用。")]
    public async Task<ToolResult<string>> ReadFileAsync(
        [Description("文件路径；相对路径基于工作区根目录")] string path,
        [Description("起始行号，从 1 开始，默认 1")] int offset = 1,
        [Description("本次最多返回的行数；0 表示按配置默认（默认 800），上限由配置决定")] int limit = 0,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // 工作区外读取需确认
        if (await ConfirmOrBlockAsync(nameof(ReadFileAsync), path,
            new Dictionary<string, object?> { ["path"] = path, ["offset"] = offset, ["limit"] = limit }) is { } blocked)
        {
            return blocked;
        }
        // 确认等待期间可能已被取消，重耗时操作不要再启动
        cancellationToken.ThrowIfCancellationRequested();

        if (Directory.Exists(path))
            return ToolResult.Fail<string>(DirectoryPathMessage(path, "读取文件需要文件路径"));

        try
        {
            var fileInfo = new FileInfo(path);
            if (fileInfo.Length > 50 * 1024 * 1024)
                return ToolResult.Fail<string>($"错误：文件过大 ({fileInfo.Length / 1024 / 1024}MB)，最大支持 50MB");

            // 行级分页：避免把大文件（日志/源码）整体塞进对话上下文撑爆 token。
            // 单次最多返回 limit 行 / 字符预算，超出则截断并给出续读的 offset。
            // 三个上限都可由 FileSystemToolOptions 调整：默认 800 行、96KB 字符，
            // 大文件先小读再按 offset 补读，比一次读满更省 token。
            var readFileMaxChars = Math.Max(4 * 1024, _options?.MaxReadChars ?? 20000);
            var readFileDefaultLines = Math.Max(1, _options?.DefaultReadLines ?? 800);
            var readFileMaxLines = Math.Max(readFileDefaultLines, _options?.MaxReadLines ?? 2000);
            offset = offset < 1 ? 1 : offset;
            limit = limit <= 0 ? readFileDefaultLines : Math.Min(limit, readFileMaxLines);

            // 二进制守卫：扩展名命中或文件头含 0x00（且非 UTF-16/32 BOM）时，按文本读出只会得到乱码，
            // 直接给出可操作提示，避免模型把乱码当内容继续推理。
            var head = await TextFileCodec.ReadHeadAsync(path, cancellationToken);
            var format = TextFileCodec.Detect(head);
            var extension = Path.GetExtension(path);
            if (IsBinaryExtension(extension) || TextFileCodec.LooksBinary(head, format))
                return ToolResult.Fail<string>(BinaryFileTypes.UnreadableMessage(path, extension));

            var sb = new StringBuilder();
            var truncated = false;
            var lineNo = 0;
            var returned = 0;
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            // 按探测到的编码解码：GBK 等非 UTF-8 源码不再出现乱码
            using var reader = new StreamReader(stream, format.Encoding, detectEncodingFromByteOrderMarks: true, bufferSize: 4096);
            string? line;
            while ((line = await reader.ReadLineAsync(cancellationToken)) != null)
            {
                lineNo++;
                if (lineNo < offset)
                    continue;

                if (returned >= limit)
                {
                    truncated = true;
                    break;
                }

                if (sb.Length + line.Length + Environment.NewLine.Length > readFileMaxChars)
                {
                    var budget = readFileMaxChars - sb.Length;
                    if (budget > 0)
                        sb.AppendLine(line.Substring(0, Math.Min(line.Length, budget)));
                    truncated = true;
                    break;
                }

                sb.AppendLine(line);
                returned++;
            }

            var lastLine = offset + returned - 1;
            if (returned == 0)
            {
                return ToolResult.Ok<string>(
                    $"[分页] 起始行 {offset} 已超出文件末尾（文件共 {lineNo} 行），本次没有返回内容。请传入更小的 offset。");
            }

            if (truncated)
            {
                sb.AppendLine();
                sb.AppendLine($"[分页] 本次返回第 {offset}-{lastLine} 行（源文件 {fileInfo.Length / 1024}KB，后面还有内容）。"
                    + $"继续读取请传 offset={lastLine + 1}；若只想定位特定内容，用 Grep 更省上下文。");
            }
            else if (offset > 1)
            {
                sb.AppendLine();
                sb.AppendLine($"[分页] 本次返回第 {offset}-{lastLine} 行（已到文件末尾，共 {lineNo} 行）。");
            }

            return ToolResult.Ok<string>(sb.ToString());
        }
        catch (FileNotFoundException ex)
        {
            Logger.Error("文件读取异常：文件不存在", ex, path);
            return ToolResult.Fail<string>($"未找到文件: {path}。请检查路径是否正确；若不确定文件位置，请先用 LS 查看目录内容，再传入目录下的具体文件路径。"
                + Environment.NewLine + PathAdvisor.Describe(path));
        }
        catch (DirectoryNotFoundException ex)
        {
            Logger.Error("文件读取异常：目录不存在", ex, path);
            return ToolResult.Fail<string>($"未找到目录: {path}。请检查路径是否正确；若不确定目录位置，请先用 LS 查看上级目录内容。"
                + Environment.NewLine + PathAdvisor.Describe(path));
        }
        catch (UnauthorizedAccessException ex)
        {
            Logger.Error("文件读取异常：权限不足", ex, path);
            return ToolResult.Fail<string>($"无法访问文件: {path}，权限不足。请检查权限或尝试其他文件。");
        }
        catch (PathTooLongException ex)
        {
            Logger.Error("文件读取异常：路径过长", ex, path);
            return ToolResult.Fail<string>($"路径过长: {path}。请缩短路径或尝试其他路径。");
        }
        catch (ArgumentException ex)
        {
            Logger.Error("文件读取异常：路径无效", ex, path);
            return ToolResult.Fail<string>($"路径无效: {path}。{ex.Message}");
        }
        catch (IOException ex)
        {
            Logger.Error("文件读取异常：文件可能被独占锁定", ex, path);
            return ToolResult.Fail<string>($"无法读取文件: {path}。文件可能被其他程序独占锁定，请关闭占用该文件的程序后重试。");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Logger.Error("文件读取异常", ex, path);
            return ToolResult.Fail<string>($"操作失败: {ex.Message}");
        }
    }

    /// <summary>
    /// 读取表格文件（xlsx/csv/tsv），按工作表与行分页返回 markdown 表格。
    /// </summary>
    /// <param name="path">表格文件路径</param>
    /// <param name="sheetName">工作表名（仅 .xlsx；为空时取第一个工作表）</param>
    /// <param name="offset">起始数据行（从 1 开始，不含表头）</param>
    /// <param name="limit">本次最多返回的数据行数</param>
    /// <param name="cancellationToken">取消令牌（用户中止回合时尽快停止长耗时操作）。</param>
    /// <returns>markdown 表格文本</returns>
    [Description("读取表格文件并返回 markdown 表格：支持 .xlsx（可指定 sheetName）与 .csv/.tsv，支持行分页。旧版 .xls 请先另存为 .xlsx。")]
    public async Task<ToolResult<string>> ReadSpreadsheetAsync(
        [Description("表格文件路径；相对路径基于工作区根目录")] string path,
        [Description("工作表名（仅 .xlsx 有效；留空取第一个工作表）")] string? sheetName = null,
        [Description("起始数据行，从 1 开始，默认 1（不含表头）")] int offset = 1,
        [Description("本次最多返回的数据行数，默认 200，最大 2000")] int limit = SpreadsheetFileReader.DefaultRowLimit,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (await ConfirmOrBlockAsync(nameof(ReadSpreadsheetAsync), path,
            new Dictionary<string, object?>
            {
                ["path"] = path,
                ["sheetName"] = sheetName,
                ["offset"] = offset,
                ["limit"] = limit
            }) is { } blocked)
        {
            return blocked;
        }
        cancellationToken.ThrowIfCancellationRequested();

        if (Directory.Exists(path))
            return ToolResult.Fail<string>(DirectoryPathMessage(path, "读取表格需要文件路径"));

        try
        {
            var fileInfo = new FileInfo(path);
            if (fileInfo.Exists && fileInfo.Length > 100 * 1024 * 1024)
                return ToolResult.Fail<string>($"错误：表格文件过大 ({fileInfo.Length / 1024 / 1024}MB)，最大支持 100MB");

            return await SpreadsheetFileReader.ReadAsync(path, sheetName, offset, limit, cancellationToken);
        }
        catch (FileNotFoundException ex)
        {
            Logger.Error("表格读取异常：文件不存在", ex, path);
            return ToolResult.Fail<string>($"未找到文件: {path}。请先用 LS 核对路径。");
        }
        catch (DirectoryNotFoundException ex)
        {
            Logger.Error("表格读取异常：目录不存在", ex, path);
            return ToolResult.Fail<string>($"未找到目录: {path}。请检查路径是否正确。");
        }
        catch (UnauthorizedAccessException ex)
        {
            Logger.Error("表格读取异常：权限不足", ex, path);
            return ToolResult.Fail<string>($"无法访问文件: {path}，权限不足。请检查权限或尝试其他文件。");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Logger.Error("表格读取异常", ex, path);
            return ToolResult.Fail<string>($"读取表格失败: {path}。{ex.Message}");
        }
    }

    /// <summary>
    /// 判断扩展名是否属于二进制文件（按文本读取只会得到乱码）。
    /// </summary>
    private static bool IsBinaryExtension(string extension) => BinaryFileTypes.Contains(extension);

    /// <summary>
    /// 写入文件内容到指定路径
    /// </summary>
    /// <param name="path">文件路径（相对或绝对）</param>
    /// <param name="content">文件内容</param>
    /// <param name="cancellationToken">取消令牌（用户中止回合时尽快停止长耗时操作）。</param>
    /// <returns>操作结果</returns>
    [Description("写入文件内容到指定路径（覆盖）。已存在文件会沿用其原编码与 BOM；新建文件用 UTF-8 无 BOM。局部修改请优先用 Edit。")]
    public async Task<ToolResult<string>> WriteFileAsync(
        [Description("文件路径（相对路径基于工作区根目录），必须包含文件名")] string path,
        [Description("要写入的完整文件内容")] string content,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // 工作区内写入免确认，工作区外需确认
        if (await ConfirmOrBlockAsync(nameof(WriteFileAsync), path,
            new Dictionary<string, object?> { ["path"] = path, ["content"] = content }) is { } blocked)
        {
            return blocked;
        }

        if (Directory.Exists(path))
            return ToolResult.Fail<string>(DirectoryPathMessage(path, "写入文件需要包含文件名的文件路径"));

        try
        {
            // 覆盖已有文件时沿用原编码，避免把 GBK 文件整体改写成 UTF-8
            var format = File.Exists(path)
                ? await TextFileCodec.DetectAsync(path, cancellationToken)
                : TextFileCodec.Utf8WithoutBom;
            await TextFileCodec.WriteAllTextAsync(path, content, format, cancellationToken);
            return ToolResult.Ok<string>($"已写入文件 {path}");
        }
        catch (DirectoryNotFoundException ex)
        {
            Logger.Error("文件写入异常：目录不存在", ex, path);
            return ToolResult.Fail<string>($"未找到目录: {path}。请检查路径是否正确，或先创建目录。");
        }
        catch (UnauthorizedAccessException ex)
        {
            Logger.Error("文件写入异常：权限不足", ex, path);
            return ToolResult.Fail<string>($"无法写入文件: {path}，权限不足。请检查权限或尝试其他路径。");
        }
        catch (PathTooLongException ex)
        {
            Logger.Error("文件写入异常：路径过长", ex, path);
            return ToolResult.Fail<string>($"路径过长: {path}。请缩短路径或尝试其他路径。");
        }
        catch (ArgumentException ex)
        {
            Logger.Error("文件写入异常：路径无效", ex, path);
            return ToolResult.Fail<string>($"路径无效: {path}。{ex.Message}");
        }
        catch (IOException ex)
        {
            Logger.Error("文件写入异常：IO 错误", ex, path);
            return ToolResult.Fail<string>($"IO 错误: {path}。{ex.Message}");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Logger.Error("文件写入异常", ex, path);
            return ToolResult.Fail<string>($"操作失败: {ex.Message}");
        }
    }

    /// <summary>
    /// 列出目录内容
    /// </summary>
    /// <param name="path">目录路径</param>
    /// <returns>目录内容</returns>
    /// <param name="cancellationToken">取消令牌（用户中止回合时尽快停止长耗时操作）。</param>
    [Description("列出目录内的子目录与文件（子目录名以 / 结尾；单次最多显示 500 项）。了解整体结构优先用 GetWorkspaceOverview。")]
    public async Task<ToolResult<string>> ListDirectoryAsync(
        [Description("目录路径；相对路径基于工作区根目录，用 \".\" 表示工作区根")] string path,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // 工作区外列目录需确认
        if (await ConfirmOrBlockAsync(nameof(ListDirectoryAsync), path,
            new Dictionary<string, object?> { ["path"] = path }) is { } blocked)
        {
            return blocked;
        }

        try
        {
            const int maxListed = 500;
            var dirs = new List<string>();
            var files = new List<string>();
            var truncated = false;

            foreach (var entry in Directory.EnumerateFileSystemEntries(path))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (dirs.Count + files.Count >= maxListed)
                {
                    truncated = true;
                    break;
                }

                var isDirectory = false;
                try
                {
                    isDirectory = (File.GetAttributes(entry) & FileAttributes.Directory) == FileAttributes.Directory;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    Logger.Debug("列目录跳过无法读取属性的项", ex, entry);
                }

                if (isDirectory)
                    dirs.Add(entry + Path.DirectorySeparatorChar);
                else
                    files.Add(entry);
            }

            dirs.Sort(StringComparer.OrdinalIgnoreCase);
            files.Sort(StringComparer.OrdinalIgnoreCase);

            var sb = new StringBuilder();
            sb.AppendLine($"目录: {Path.GetFullPath(path)}");
            sb.AppendLine($"子目录 {dirs.Count} 个，文件 {files.Count} 个"
                + (truncated ? $"（已达 {maxListed} 项上限，未列全，请缩小目录范围）" : string.Empty));
            foreach (var dir in dirs)
                sb.AppendLine(dir);
            foreach (var file in files)
                sb.AppendLine(file);
            if (dirs.Count == 0 && files.Count == 0)
                sb.AppendLine("（空目录）");

            return ToolResult.Ok<string>(sb.ToString().TrimEnd());
        }
        catch (DirectoryNotFoundException ex)
        {
            Logger.Error("列出目录异常：目录不存在", ex, path);
            return ToolResult.Fail<string>($"未找到目录: {path}。请检查路径是否正确，或尝试其他路径。"
                + Environment.NewLine + PathAdvisor.Describe(path));
        }
        catch (UnauthorizedAccessException ex)
        {
            Logger.Error("列出目录异常：权限不足", ex, path);
            return ToolResult.Fail<string>($"无法访问目录: {path}，权限不足。请检查权限或尝试其他目录。");
        }
        catch (PathTooLongException ex)
        {
            Logger.Error("列出目录异常：路径过长", ex, path);
            return ToolResult.Fail<string>($"路径过长: {path}。请缩短路径或尝试其他路径。");
        }
        catch (ArgumentException ex)
        {
            Logger.Error("列出目录异常：路径无效", ex, path);
            return ToolResult.Fail<string>($"路径无效: {path}。{ex.Message}");
        }
        catch (IOException ex)
        {
            Logger.Error("列出目录异常：IO 错误", ex, path);
            return ToolResult.Fail<string>($"IO 错误: {path}。{ex.Message}");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Logger.Error("列出目录异常", ex, path);
            return ToolResult.Fail<string>($"操作失败: {ex.Message}");
        }
    }

    /// <summary>
    /// 获取工作区概览：目录树（限 3 层）+ 文件类型统计 + 关键文件列表。
    /// 一次调用即可让 AI 了解工作区整体结构，避免多次 ListDirectory 探索。
    /// </summary>
    /// <param name="rootPath">工作区根目录</param>
    /// <returns>工作区概览信息</returns>
    /// <param name="cancellationToken">取消令牌（用户中止回合时尽快停止长耗时操作）。</param>
    [Description("获取工作区概览：目录树（限3层）+ 文件类型统计 + 关键文件。一次调用了解工作区结构，避免多次 LS。")]
    public async Task<ToolResult<string>> GetWorkspaceOverviewAsync(
        [Description("工作区根目录；传 \".\" 表示当前工作区根")] string rootPath,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // 相对路径（含 "."）已由参数绑定锚定到工作区根，这里不再按进程 CWD 解析；
        // 仅对直接调用（未经过绑定）做空值保底。
        var resolvedPath = string.IsNullOrEmpty(rootPath)
            ? Path.GetFullPath(".")
            : rootPath;

        if (await ConfirmOrBlockAsync(nameof(GetWorkspaceOverviewAsync), resolvedPath,
            new Dictionary<string, object?> { ["rootPath"] = resolvedPath }) is { } blocked)
        {
            return blocked;
        }
        // 确认等待期间可能已被取消，重耗时操作不要再启动
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            var fullPath = Path.GetFullPath(resolvedPath);
            if (!Directory.Exists(fullPath))
                return ToolResult.Fail<string>($"未找到工作区: {resolvedPath}。请检查路径是否正确。");

            var sb = new StringBuilder();
            sb.AppendLine($"# 工作区概览: {Path.GetFileName(fullPath)}");
            sb.AppendLine($"根目录: {fullPath}");
            sb.AppendLine();

            // 1. 目录树（限 3 层）
            sb.AppendLine("## 目录结构（3 层）");
            sb.AppendLine("```");
            BuildDirectoryTree(fullPath, 0, 3, sb, fullPath, cancellationToken);
            sb.AppendLine("```");
            sb.AppendLine();

            // 2. 文件类型统计 + 3. 关键文件（合并为一次遍历）
            var extCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var keyFiles = new List<string>();
            CollectWorkspaceStats(fullPath, fullPath, extCounts, keyFiles, maxKeyDepth: 2, currentDepth: 0, cancellationToken: cancellationToken);

            sb.AppendLine("## 文件类型统计");
            var totalFiles = extCounts.Values.Sum();
            sb.AppendLine($"总文件数: {totalFiles}");
            sb.AppendLine();
            sb.AppendLine("| 扩展名 | 数量 | 占比 |");
            sb.AppendLine("|--------|------|------|");
            foreach (var kv in extCounts.OrderByDescending(k => k.Value).Take(15))
            {
                var pct = totalFiles > 0 ? (kv.Value * 100.0 / totalFiles).ToString("F1") : "0";
                sb.AppendLine($"| {kv.Key} | {kv.Value} | {pct}% |");
            }
            sb.AppendLine();

            sb.AppendLine("## 关键文件");
            if (keyFiles.Count > 0)
            {
                foreach (var f in keyFiles)
                    sb.AppendLine($"- {f}");
            }
            else
            {
                sb.AppendLine("-（未发现关键配置文件）");
            }

            return ToolResult.Ok<string>(sb.ToString().TrimEnd());
        }
        catch (UnauthorizedAccessException ex)
        {
            Logger.Error("工作区概览异常：权限不足", ex, rootPath);
            return ToolResult.Fail<string>($"无法访问工作区: {rootPath}，权限不足。请检查权限。");
        }
        catch (DirectoryNotFoundException ex)
        {
            Logger.Error("工作区概览异常：目录不存在", ex, rootPath);
            return ToolResult.Fail<string>($"未找到工作区: {rootPath}。请检查路径是否正确。");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Logger.Error("工作区概览异常", ex, rootPath);
            return ToolResult.Fail<string>($"操作失败: {ex.Message}");
        }
    }

    /// <summary>
    /// 递归构建目录树字符串。
    /// </summary>
    private static void BuildDirectoryTree(string dir, int depth, int maxDepth, StringBuilder sb, string rootPath, CancellationToken cancellationToken = default)
    {
        if (depth > maxDepth) return;
        cancellationToken.ThrowIfCancellationRequested();

        var indent = depth == 0 ? "" : new string(' ', depth * 2);
        var dirName = depth == 0 ? Path.GetFileName(rootPath) : Path.GetFileName(dir);
        sb.AppendLine($"{indent}{dirName}/");

        if (depth >= maxDepth) return;

        string[] subdirs;
        try
        {
            subdirs = Directory.GetDirectories(dir);
        }
        catch (UnauthorizedAccessException ex)
        {
            Logger.Debug("目录树构建跳过子目录：权限不足", ex, dir);
            return;
        }
        catch (DirectoryNotFoundException ex)
        {
            Logger.Debug("目录树构建跳过子目录：目录不存在", ex, dir);
            return;
        }

        string[] files;
        try
        {
            files = Directory.GetFiles(dir);
        }
        catch (UnauthorizedAccessException ex)
        {
            Logger.Debug("目录树构建跳过文件：权限不足", ex, dir);
            return;
        }
        catch (DirectoryNotFoundException ex)
        {
            Logger.Debug("目录树构建跳过文件：目录不存在", ex, dir);
            return;
        }

        var visibleSubdirs = subdirs
            .Where(d => !ExcludedDirectoryNames.Contains(Path.GetFileName(d)))
            .OrderBy(d => d)
            .Take(20)
            .ToList();

        var visibleFiles = files
            .OrderBy(f => f)
            .Take(10)
            .ToList();

        var childIndent = new string(' ', (depth + 1) * 2);

        foreach (var subdir in visibleSubdirs)
        {
            BuildDirectoryTree(subdir, depth + 1, maxDepth, sb, rootPath, cancellationToken);
        }

        foreach (var file in visibleFiles)
        {
            sb.AppendLine($"{childIndent}{Path.GetFileName(file)}");
        }

        if (subdirs.Length > visibleSubdirs.Count)
            sb.AppendLine($"{childIndent}... ({subdirs.Length - visibleSubdirs.Count} 个目录已省略)");
        if (files.Length > visibleFiles.Count)
            sb.AppendLine($"{childIndent}... ({files.Length - visibleFiles.Count} 个文件已省略)");
    }

    /// <summary>
    /// 单次遍历同时统计文件扩展名分布和收集关键配置文件。
    /// </summary>
    private static void CollectWorkspaceStats(
        string dir, string rootPath,
        Dictionary<string, int> extCounts, List<string> keyFiles,
        int maxKeyDepth, int currentDepth, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string[] entries;
        try
        {
            entries = Directory.GetFileSystemEntries(dir);
        }
        catch (UnauthorizedAccessException) { return; }
        catch (DirectoryNotFoundException) { return; }

        foreach (var entry in entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var attr = File.GetAttributes(entry);
            if ((attr & FileAttributes.Directory) == FileAttributes.Directory)
            {
                var name = Path.GetFileName(entry);
                if (ExcludedDirectoryNames.Contains(name)) continue;
                CollectWorkspaceStats(entry, rootPath, extCounts, keyFiles, maxKeyDepth, currentDepth + 1, cancellationToken);
            }
            else
            {
                var ext = Path.GetExtension(entry);
                if (string.IsNullOrEmpty(ext)) ext = "(无扩展名)";
                extCounts.TryGetValue(ext, out var count);
                extCounts[ext] = count + 1;

                if (currentDepth <= maxKeyDepth && KeyFileNames.Contains(Path.GetFileName(entry)))
                {
                    var relativePath = Path.GetRelativePath(rootPath, entry).Replace('\\', '/');
                    keyFiles.Add(relativePath);
                }
            }
        }
    }

    /// <summary>
    /// 删除文件
    /// </summary>
    /// <param name="path">文件路径</param>
    /// <returns>删除结果</returns>
    /// <param name="cancellationToken">取消令牌（用户中止回合时尽快停止长耗时操作）。</param>
    [Description("删除文件（无论是否在工作区内，都必须确认）")]
    public async Task<ToolResult<string>> DeleteFileAsync(
        [Description("要删除的文件路径；相对路径基于工作区根目录")] string path,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // 删除操作：始终需要确认
        if (await ConfirmOrBlockAsync(nameof(DeleteFileAsync), path,
            new Dictionary<string, object?> { ["path"] = path }) is { } blocked)
        {
            return blocked;
        }

        try
        {
            if (Directory.Exists(path))
                return ToolResult.Fail<string>(DirectoryPathMessage(path, "删除文件需要文件路径；如需删除目录请改用 DeleteDirectory"));

            if (!File.Exists(path))
                return ToolResult.Fail<string>($"错误：文件不存在 ({path})");

            File.Delete(path);
            return ToolResult.Ok<string>($"已删除文件 {path}");
        }
        catch (FileNotFoundException ex)
        {
            Logger.Error("文件删除异常：文件不存在", ex, path);
            return ToolResult.Fail<string>($"未找到文件: {path}。请检查路径是否正确。");
        }
        catch (UnauthorizedAccessException ex)
        {
            Logger.Error("文件删除异常：权限不足", ex, path);
            return ToolResult.Fail<string>($"无法删除文件: {path}，权限不足。请检查权限。");
        }
        catch (PathTooLongException ex)
        {
            Logger.Error("文件删除异常：路径过长", ex, path);
            return ToolResult.Fail<string>($"路径过长: {path}。请缩短路径或尝试其他路径。");
        }
        catch (ArgumentException ex)
        {
            Logger.Error("文件删除异常：路径无效", ex, path);
            return ToolResult.Fail<string>($"路径无效: {path}。{ex.Message}");
        }
        catch (IOException ex)
        {
            Logger.Error("文件删除异常：IO 错误", ex, path);
            return ToolResult.Fail<string>($"IO 错误: {path}。{ex.Message}");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Logger.Error("文件删除异常", ex, path);
            return ToolResult.Fail<string>($"操作失败: {ex.Message}");
        }
    }

    /// <summary>
    /// 删除目录（递归删除所有子项）
    /// </summary>
    /// <param name="path">目录路径</param>
    /// <returns>删除结果</returns>
    /// <param name="cancellationToken">取消令牌（用户中止回合时尽快停止长耗时操作）。</param>
    [Description("删除目录及其所有内容（无论是否在工作区内，都必须确认）")]
    public async Task<ToolResult<string>> DeleteDirectoryAsync(
        [Description("要删除的目录路径（递归删除全部内容）；相对路径基于工作区根目录")] string path,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // 删除操作：始终需要确认
        if (await ConfirmOrBlockAsync(nameof(DeleteDirectoryAsync), path,
            new Dictionary<string, object?> { ["path"] = path }) is { } blocked)
        {
            return blocked;
        }

        try
        {
            if (!Directory.Exists(path))
                return ToolResult.Fail<string>($"错误：目录不存在 ({path})");

            Directory.Delete(path, recursive: true);
            return ToolResult.Ok<string>($"已删除目录 {path}");
        }
        catch (DirectoryNotFoundException ex)
        {
            Logger.Error("目录删除异常：目录不存在", ex, path);
            return ToolResult.Fail<string>($"未找到目录: {path}。请检查路径是否正确。");
        }
        catch (UnauthorizedAccessException ex)
        {
            Logger.Error("目录删除异常：权限不足", ex, path);
            return ToolResult.Fail<string>($"无法删除目录: {path}，权限不足。请检查权限。");
        }
        catch (PathTooLongException ex)
        {
            Logger.Error("目录删除异常：路径过长", ex, path);
            return ToolResult.Fail<string>($"路径过长: {path}。请缩短路径或尝试其他路径。");
        }
        catch (ArgumentException ex)
        {
            Logger.Error("目录删除异常：路径无效", ex, path);
            return ToolResult.Fail<string>($"路径无效: {path}。{ex.Message}");
        }
        catch (IOException ex)
        {
            Logger.Error("目录删除异常：IO 错误", ex, path);
            return ToolResult.Fail<string>($"IO 错误: {path}。{ex.Message}");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Logger.Error("目录删除异常", ex, path);
            return ToolResult.Fail<string>($"操作失败: {ex.Message}");
        }
    }

    /// <summary>
    /// 按文件名模式搜索文件
    /// </summary>
    /// <param name="rootPath">搜索根目录</param>
    /// <param name="pattern">glob 模式</param>
    /// <param name="maxResults">最大返回数量</param>
    /// <returns>匹配的文件列表</returns>
    /// <param name="cancellationToken">取消令牌（用户中止回合时尽快停止长耗时操作）。</param>
    [Description("按文件名模式搜索文件，支持 glob 通配符（如 *.cs、**/*.cs）。互相独立的搜索请在同一条消息里并发发出（一次 3–5 个），不要相邻轮次逐个调用。")]
    public async Task<ToolResult<string>> SearchFilesAsync(
        [Description("搜索根目录；相对路径基于工作区根目录，不传表示工作区根")] string rootPath,
        [Description("文件名 glob 模式，如 *.cs、**/*.cs、appsettings.*.json")] string pattern,
        [Description("最多返回的匹配数量，默认 100")] int maxResults = 100,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // 工作区外搜索需确认
        if (await ConfirmOrBlockAsync(nameof(SearchFilesAsync), rootPath,
            new Dictionary<string, object?> { ["rootPath"] = rootPath, ["pattern"] = pattern }) is { } blocked)
        {
            return blocked;
        }
        // 确认等待期间可能已被取消，重耗时操作不要再启动
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            // 收敛到一个有界上限：模型可能给出上万，结果集会直接撑爆上下文
            maxResults = Math.Clamp(maxResults, 1, Math.Max(1, _options?.MaxSearchResults ?? 500));
            var globRegex = GlobMatcher.CompileGlobPattern(pattern);
            var matchFullPath = !GlobMatcher.IsFileNameOnly(pattern);
            var results = new List<string>();
            foreach (var file in EnumerateFilesSafe(rootPath, cancellationToken))
            {
                var ext = Path.GetExtension(file);
                if (!string.IsNullOrEmpty(ext) && BinaryFileExtensions.Contains(ext))
                    continue;

                if (GlobMatcher.IsMatch(file, globRegex, rootPath, matchFullPath))
                {
                    results.Add(file);
                    if (results.Count >= maxResults)
                        break;
                }
            }

            if (results.Count == 0)
                return ToolResult.Ok<string>("未找到匹配的文件");

            var output = new StringBuilder();
            output.AppendLine($"找到 {results.Count} 个匹配文件：");
            foreach (var file in results)
                output.AppendLine(file);

            return ToolResult.Ok<string>(output.ToString().TrimEnd());
        }
        catch (DirectoryNotFoundException ex)
        {
            Logger.Error("搜索文件异常：目录不存在", ex, rootPath);
            return ToolResult.Fail<string>($"未找到目录: {rootPath}。请检查路径是否正确。");
        }
        catch (UnauthorizedAccessException ex)
        {
            Logger.Error("搜索文件异常：权限不足", ex, rootPath);
            return ToolResult.Fail<string>($"无法访问目录: {rootPath}，权限不足。请检查权限。");
        }
        catch (PathTooLongException ex)
        {
            Logger.Error("搜索文件异常：路径过长", ex, rootPath);
            return ToolResult.Fail<string>($"路径过长: {rootPath}。请缩短路径或尝试其他路径。");
        }
        catch (ArgumentException ex)
        {
            Logger.Error("搜索文件异常：路径无效", ex, rootPath);
            return ToolResult.Fail<string>($"路径无效: {rootPath}。{ex.Message}");
        }
        catch (IOException ex)
        {
            Logger.Error("搜索文件异常：IO 错误", ex, rootPath);
            return ToolResult.Fail<string>($"IO 错误: {rootPath}。{ex.Message}");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Logger.Error("搜索文件异常", ex, rootPath);
            return ToolResult.Fail<string>($"操作失败: {ex.Message}");
        }
    }

    /// <summary>
    /// 按正则表达式搜索文件内容
    /// </summary>
    /// <param name="rootPath">搜索根目录</param>
    /// <param name="pattern">正则表达式</param>
    /// <param name="filePattern">文件名 glob 过滤</param>
    /// <param name="maxResults">最大返回匹配行数</param>
    /// <returns>匹配的文件路径、行号和行内容</returns>
    /// <param name="cancellationToken">取消令牌（用户中止回合时尽快停止长耗时操作）。</param>
    [Description("按正则表达式搜索文件内容，返回匹配的文件路径、行号和行内容；被跳过的二进制/超大/读取失败文件会在结果末尾列出。互相独立的搜索请在同一条消息里并发发出（一次 3–5 个），不要相邻轮次逐个调用。")]
    public async Task<ToolResult<string>> GrepAsync(
        [Description("搜索根目录；相对路径基于工作区根目录，不传表示工作区根")] string rootPath,
        [Description("正则表达式（不区分大小写，5 秒超时）")] string pattern,
        [Description("只看匹配这些文件的 glob，如 *.cs、src/**/*.cs；留空表示所有文本文件")] string? filePattern = null,
        [Description("最多返回的匹配行数，默认 100")] int maxResults = 100,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // 工作区外搜索需确认
        if (await ConfirmOrBlockAsync(nameof(GrepAsync), rootPath,
            new Dictionary<string, object?> { ["rootPath"] = rootPath, ["pattern"] = pattern }) is { } blocked)
        {
            return blocked;
        }
        // 确认等待期间可能已被取消，重耗时操作不要再启动
        cancellationToken.ThrowIfCancellationRequested();

        // 根路径既不是文件也不是目录：直接给出可执行提示，不要把「参数错误」这类底层异常原样丢给模型。
        // 路径是「文件」是合法输入（按单文件搜索），只有两种都不是才需要纠正调用方。
        if (!File.Exists(rootPath) && !Directory.Exists(rootPath))
        {
            Logger.Warn($"Grep 根路径无效（既非文件也非目录）: {rootPath}");
            return ToolResult.Fail<string>(
                $"路径无效: {rootPath}。该路径既不是文件也不是目录。"
                + "rootPath 需要是目录（会递归搜索）；若只想搜一个文件，传它所在的目录并用 filePattern 过滤，"
                + "或直接用 ReadFile 读取该文件。"
                + Environment.NewLine + PathAdvisor.Describe(rootPath));
        }

        // 结果条数收敛：模型给出的 maxResults 可能没有上限，匹配集会把上下文挤爆
        var maxGrepResults = Math.Max(1, _options?.MaxGrepResults ?? 500);
        maxResults = Math.Clamp(maxResults, 1, maxGrepResults);
        var maxLineChars = Math.Max(0, _options?.MaxGrepLineChars ?? 500);

        try
        {
            var regex = new Regex(pattern, RegexOptions.IgnoreCase, TimeSpan.FromSeconds(5));
            Regex? filePatternRegex = null;
            bool matchFullPath = false;
            if (filePattern != null)
            {
                filePatternRegex = GlobMatcher.CompileGlobPattern(filePattern);
                matchFullPath = !GlobMatcher.IsFileNameOnly(filePattern);
            }

            var results = new List<string>();
            var skippedBinary = 0;
            var skippedTooLarge = 0;
            var readErrors = 0;
            var skippedExcludedDirs = 0;
            const long maxFileBytes = 5 * 1024 * 1024;

            foreach (var file in EnumerateFilesSafeCore(rootPath, cancellationToken, () => skippedExcludedDirs++))
            {
                if (filePatternRegex != null && !GlobMatcher.IsMatch(file, filePatternRegex, rootPath, matchFullPath))
                    continue;

                var ext = Path.GetExtension(file);
                if (!string.IsNullOrEmpty(ext) && BinaryFileExtensions.Contains(ext))
                {
                    skippedBinary++;
                    continue;
                }

                try
                {
                    using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                    if (stream.Length > maxFileBytes)
                    {
                        skippedTooLarge++;
                        continue;
                    }

                    // 按探测编码解码（GBK 源码也能命中中文关键字），并跳过含 0x00 的伪文本文件
                    var head = new byte[4096];
                    var headRead = await stream.ReadAsync(head.AsMemory(0, head.Length), cancellationToken);
                    var format = TextFileCodec.Detect(head.AsSpan(0, headRead));
                    if (TextFileCodec.LooksBinary(head.AsSpan(0, headRead), format))
                    {
                        skippedBinary++;
                        continue;
                    }
                    stream.Position = 0;

                    using var reader = new StreamReader(stream, format.Encoding, detectEncodingFromByteOrderMarks: true, bufferSize: 4096);
                    var lineNumber = 0;
                    string? line;
                    while ((line = await reader.ReadLineAsync(cancellationToken)) != null)
                    {
                        lineNumber++;
                        if (regex.IsMatch(line))
                        {
                            // 单行也必须有上限：压缩后的 JS/JSON 一行就可能上百万字符
                            var matched = line.Trim();
                            if (maxLineChars > 0 && matched.Length > maxLineChars)
                            {
                                matched = matched[..maxLineChars]
                                    + $"…[单行已截断，原始 {matched.Length:N0} 字符]";
                            }
                            results.Add($"{file}:{lineNumber}: {matched}");
                            if (results.Count >= maxResults)
                                break;
                        }
                    }
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    readErrors++;
                    continue;
                }

                if (results.Count >= maxResults)
                    break;
            }

            // 跳过项必须显式告知：否则「未找到匹配的内容」会让模型误判"文件里没有"，
            // 进而改用脚本绕过文件工具（历史失败场景之一）。
            var skipNote = BuildGrepSkipNote(skippedBinary, skippedTooLarge, readErrors, skippedExcludedDirs);

            if (results.Count == 0)
            {
                var emptyMessage = "未找到匹配的内容。";
                if (skipNote.Length > 0)
                    emptyMessage += "\n" + skipNote;
                return ToolResult.Ok<string>(emptyMessage);
            }

            var output = new StringBuilder();
            output.AppendLine($"找到 {results.Count} 处匹配：");
            foreach (var match in results)
                output.AppendLine(match);

            if (results.Count >= maxResults)
                output.AppendLine($"\n结果已截断，当前显示前 {maxResults} 处匹配（单次上限 {maxGrepResults}）。缩小搜索范围或按文件过滤查看更多。");
            if (skipNote.Length > 0)
                output.AppendLine(skipNote);

            return ToolResult.Ok<string>(output.ToString().TrimEnd());
        }
        catch (RegexMatchTimeoutException ex)
        {
            Logger.Error("搜索内容异常：正则匹配超时", ex, pattern);
            return ToolResult.Fail<string>($"正则匹配超时: {pattern}。请简化正则表达式。");
        }
        catch (ArgumentException ex)
        {
            Logger.Error("搜索内容异常：正则表达式无效", ex, pattern);
            return ToolResult.Fail<string>($"正则表达式无效: {pattern}。{ex.Message}");
        }
        catch (DirectoryNotFoundException ex)
        {
            Logger.Error("搜索内容异常：目录不存在", ex, rootPath);
            return ToolResult.Fail<string>($"未找到目录: {rootPath}。请检查路径是否正确。");
        }
        catch (UnauthorizedAccessException ex)
        {
            Logger.Error("搜索内容异常：权限不足", ex, rootPath);
            return ToolResult.Fail<string>($"无法访问目录: {rootPath}，权限不足。请检查权限。");
        }
        catch (PathTooLongException ex)
        {
            Logger.Error("搜索内容异常：路径过长", ex, rootPath);
            return ToolResult.Fail<string>($"路径过长: {rootPath}。请缩短路径或尝试其他路径。");
        }
        catch (IOException ex)
        {
            Logger.Error("搜索内容异常：IO 错误", ex, rootPath);
            return ToolResult.Fail<string>($"IO 错误: {rootPath}。{ex.Message}");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Logger.Error("搜索内容异常", ex, rootPath);
            return ToolResult.Fail<string>($"操作失败: {ex.Message}");
        }
    }

    /// <summary>
    /// 汇总 Grep 跳过/失败的文件数，生成透明提示；无跳过项时返回空串。
    /// </summary>
    private static string BuildGrepSkipNote(
        int skippedBinary, int skippedTooLarge, int readErrors, int skippedExcludedDirs = 0)
    {
        if (skippedBinary == 0 && skippedTooLarge == 0 && readErrors == 0 && skippedExcludedDirs == 0)
            return string.Empty;

        var parts = new List<string>(4);
        if (skippedBinary > 0) parts.Add($"{skippedBinary} 个二进制文件");
        if (skippedTooLarge > 0) parts.Add($"{skippedTooLarge} 个超过 5MB 的文件");
        if (readErrors > 0) parts.Add($"{readErrors} 个读取失败的文件");
        if (skippedExcludedDirs > 0)
            parts.Add($"{skippedExcludedDirs} 个产物/依赖目录（如 wwwroot、node_modules、bin、obj、dist）");
        return $"[提示] 本次搜索未检索：{string.Join("、", parts)}。其中的内容可能被漏掉，必要时改用 Read/ReadSpreadsheet 定向确认。";
    }

    /// <summary>
    /// 创建目录
    /// </summary>
    /// <param name="path">目录路径</param>
    /// <returns>创建结果</returns>
    /// <param name="cancellationToken">取消令牌（用户中止回合时尽快停止长耗时操作）。</param>
    [Description("创建目录，支持递归创建父目录")]
    public async Task<ToolResult<string>> CreateDirectoryAsync(
        [Description("要创建的目录路径；相对路径基于工作区根目录，父目录不存在会自动创建")] string path,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (await ConfirmOrBlockAsync(nameof(CreateDirectoryAsync), path,
            new Dictionary<string, object?> { ["path"] = path }) is { } blocked)
        {
            return blocked;
        }

        try
        {
            if (Directory.Exists(path))
                return ToolResult.Ok<string>($"目录已存在: {path}");

            Directory.CreateDirectory(path);
            return ToolResult.Ok<string>($"已创建目录 {path}");
        }
        catch (DirectoryNotFoundException ex)
        {
            Logger.Error("创建目录异常：父目录不存在", ex, path);
            return ToolResult.Fail<string>($"父目录不存在: {path}。请检查路径是否正确。");
        }
        catch (UnauthorizedAccessException ex)
        {
            Logger.Error("创建目录异常：权限不足", ex, path);
            return ToolResult.Fail<string>($"无法创建目录: {path}，权限不足。请检查权限。");
        }
        catch (PathTooLongException ex)
        {
            Logger.Error("创建目录异常：路径过长", ex, path);
            return ToolResult.Fail<string>($"路径过长: {path}。请缩短路径或尝试其他路径。");
        }
        catch (ArgumentException ex)
        {
            Logger.Error("创建目录异常：路径无效", ex, path);
            return ToolResult.Fail<string>($"路径无效: {path}。{ex.Message}");
        }
        catch (IOException ex)
        {
            Logger.Error("创建目录异常：IO 错误", ex, path);
            return ToolResult.Fail<string>($"IO 错误: {path}。{ex.Message}");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Logger.Error("创建目录异常", ex, path);
            return ToolResult.Fail<string>($"操作失败: {ex.Message}");
        }
    }

    /// <summary>
    /// 复制文件
    /// </summary>
    /// <param name="sourcePath">源文件路径</param>
    /// <param name="destPath">目标路径</param>
    /// <param name="overwrite">是否覆盖</param>
    /// <returns>复制结果</returns>
    /// <param name="cancellationToken">取消令牌（用户中止回合时尽快停止长耗时操作）。</param>
    [Description("复制文件到目标路径")]
    public async Task<ToolResult<string>> CopyFileAsync(
        [Description("源文件路径（必须是文件）；相对路径基于工作区根目录")] string sourcePath,
        [Description("目标文件路径（含文件名，不能是目录）；相对路径基于工作区根目录")] string destPath,
        [Description("目标已存在时是否覆盖，默认 false")] bool overwrite = false,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var confirmArgs = new Dictionary<string, object?>
        {
            ["sourcePath"] = sourcePath,
            ["destPath"] = destPath,
            ["overwrite"] = overwrite
        };

        // 源、目标路径分别评估；Plan 模式下首次命中即返回，避免重复记录计划项
        if (await ConfirmOrBlockAsync(nameof(CopyFileAsync), sourcePath, confirmArgs) is { } blockedSource)
        {
            return blockedSource;
        }

        if (await ConfirmOrBlockAsync(nameof(CopyFileAsync), destPath, confirmArgs) is { } blockedDest)
        {
            return blockedDest;
        }

        try
        {
            if (Directory.Exists(sourcePath))
                return ToolResult.Fail<string>(DirectoryPathMessage(sourcePath, "复制源必须是文件"));

            if (!File.Exists(sourcePath))
                return ToolResult.Fail<string>($"错误：源文件不存在 ({sourcePath})");

            if (Directory.Exists(destPath))
                return ToolResult.Fail<string>(DirectoryPathMessage(destPath, "复制目标是文件路径（含文件名），不能是目录"));

            var sourceInfo = new FileInfo(sourcePath);
            if (sourceInfo.Length > 500 * 1024 * 1024)
                return ToolResult.Fail<string>($"错误：源文件过大 ({sourceInfo.Length / 1024 / 1024}MB)，复制操作最大支持 500MB");

            if (!overwrite && File.Exists(destPath))
                return ToolResult.Fail<string>($"错误：目标文件已存在 ({destPath})，如需覆盖请设置 overwrite=true");

            using var sourceStream = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var destStream = new FileStream(destPath, FileMode.Create, FileAccess.Write, FileShare.None);
            await sourceStream.CopyToAsync(destStream, cancellationToken).ConfigureAwait(false);
            return ToolResult.Ok<string>($"已复制文件 {sourcePath} -> {destPath}");
        }
        catch (FileNotFoundException ex)
        {
            Logger.Error("复制文件异常：源文件不存在", ex, sourcePath);
            return ToolResult.Fail<string>($"未找到源文件: {sourcePath}。请检查路径是否正确。");
        }
        catch (DirectoryNotFoundException ex)
        {
            Logger.Error("复制文件异常：目录不存在", ex, destPath);
            return ToolResult.Fail<string>($"未找到目标目录: {destPath}。请检查路径是否正确。");
        }
        catch (UnauthorizedAccessException ex)
        {
            Logger.Error("复制文件异常：权限不足", ex, destPath);
            return ToolResult.Fail<string>($"无法访问路径: {destPath}，权限不足。请检查权限。");
        }
        catch (PathTooLongException ex)
        {
            Logger.Error("复制文件异常：路径过长", ex, destPath);
            return ToolResult.Fail<string>($"路径过长: {destPath}。请缩短路径或尝试其他路径。");
        }
        catch (ArgumentException ex)
        {
            Logger.Error("复制文件异常：路径无效", ex, destPath);
            return ToolResult.Fail<string>($"路径无效: {destPath}。{ex.Message}");
        }
        catch (IOException ex)
        {
            Logger.Error("复制文件异常：文件可能被独占锁定", ex, destPath);
            return ToolResult.Fail<string>($"无法复制文件: 文件可能被其他程序独占锁定，请关闭占用该文件的程序后重试。详细信息: {ex.Message}");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Logger.Error("复制文件异常", ex, destPath);
            return ToolResult.Fail<string>($"操作失败: {ex.Message}");
        }
    }

    /// <summary>
    /// 移动或重命名文件
    /// </summary>
    /// <param name="sourcePath">源文件路径</param>
    /// <param name="destPath">目标路径</param>
    /// <returns>移动结果</returns>
    /// <param name="cancellationToken">取消令牌（用户中止回合时尽快停止长耗时操作）。</param>
    [Description("移动或重命名文件")]
    public async Task<ToolResult<string>> MoveFileAsync(
        [Description("源文件路径（必须是文件）；相对路径基于工作区根目录")] string sourcePath,
        [Description("目标文件路径（含文件名，不能是已存在的文件或目录）；相对路径基于工作区根目录")] string destPath,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var confirmArgs = new Dictionary<string, object?>
        {
            ["sourcePath"] = sourcePath,
            ["destPath"] = destPath
        };

        // 源、目标路径分别评估；Plan 模式下首次命中即返回，避免重复记录计划项
        if (await ConfirmOrBlockAsync(nameof(MoveFileAsync), sourcePath, confirmArgs) is { } blockedSource)
        {
            return blockedSource;
        }

        if (await ConfirmOrBlockAsync(nameof(MoveFileAsync), destPath, confirmArgs) is { } blockedDest)
        {
            return blockedDest;
        }

        try
        {
            if (Directory.Exists(sourcePath))
                return ToolResult.Fail<string>(DirectoryPathMessage(sourcePath, "移动源必须是文件"));

            if (!File.Exists(sourcePath))
                return ToolResult.Fail<string>($"错误：源文件不存在 ({sourcePath})");

            if (Directory.Exists(destPath))
                return ToolResult.Fail<string>(DirectoryPathMessage(destPath, "移动目标是文件路径（含文件名），不能是目录"));

            if (File.Exists(destPath))
                return ToolResult.Fail<string>($"错误：目标文件已存在 ({destPath})，无法覆盖");

            File.Move(sourcePath, destPath);
            return ToolResult.Ok<string>($"已移动文件 {sourcePath} -> {destPath}");
        }
        catch (FileNotFoundException ex)
        {
            Logger.Error("移动文件异常：源文件不存在", ex, sourcePath);
            return ToolResult.Fail<string>($"未找到源文件: {sourcePath}。请检查路径是否正确。");
        }
        catch (DirectoryNotFoundException ex)
        {
            Logger.Error("移动文件异常：目录不存在", ex, destPath);
            return ToolResult.Fail<string>($"未找到目标目录: {destPath}。请检查路径是否正确。");
        }
        catch (UnauthorizedAccessException ex)
        {
            Logger.Error("移动文件异常：权限不足", ex, destPath);
            return ToolResult.Fail<string>($"无法访问路径: {destPath}，权限不足。请检查权限。");
        }
        catch (PathTooLongException ex)
        {
            Logger.Error("移动文件异常：路径过长", ex, destPath);
            return ToolResult.Fail<string>($"路径过长: {destPath}。请缩短路径或尝试其他路径。");
        }
        catch (ArgumentException ex)
        {
            Logger.Error("移动文件异常：路径无效", ex, destPath);
            return ToolResult.Fail<string>($"路径无效: {destPath}。{ex.Message}");
        }
        catch (IOException ex)
        {
            Logger.Error("移动文件异常：IO 错误", ex, destPath);
            return ToolResult.Fail<string>($"IO 错误: {destPath}。{ex.Message}");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Logger.Error("移动文件异常", ex, destPath);
            return ToolResult.Fail<string>($"操作失败: {ex.Message}");
        }
    }

    /// <summary>
    /// 对文件执行精确字符串替换。old_string 必须唯一（或设置 replace_all）。
    /// </summary>
    /// <param name="path">目标文件路径。</param>
    /// <param name="old_string">待替换的原文。</param>
    /// <param name="new_string">替换后的新文本。</param>
    /// <param name="replace_all">是否替换全部匹配。</param>
    /// <returns>替换结果。</returns>
    /// <param name="cancellationToken">取消令牌（用户中止回合时尽快停止长耗时操作）。</param>
    [Description("对文件执行精确字符串替换（old_string → new_string）。默认要求 old_string 唯一，多点替换请用 MultiEdit 或 replace_all=true。创建/覆盖整个文件请用 Write；同一批改动涉及多个文件时用 BatchEdit 一次完成，不要逐个 Edit。")]
    public async Task<ToolResult<string>> EditFileAsync(
        [Description("目标文件路径；相对路径基于工作区根目录")] string path,
        [Description("待替换的原文，必须与文件内容逐字符一致（含空白/缩进/换行），默认还要求全文唯一")] string old_string,
        [Description("替换后的新文本；传空字符串表示删除 old_string")] string new_string,
        [Description("是否替换全部匹配，默认 false（多处匹配会报错并要求扩大上下文）")] bool replace_all = false,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (await ConfirmOrBlockAsync(nameof(EditFileAsync), path,
            new Dictionary<string, object?> { ["path"] = path, ["old_string"] = old_string, ["new_string"] = new_string, ["replace_all"] = replace_all }) is { } blocked)
        {
            return blocked;
        }

        if (string.IsNullOrEmpty(old_string))
            return ToolResult.Fail<string>("old_string 不能为空；如需创建/覆盖整个文件请用 Write。");

        if (Directory.Exists(path))
            return ToolResult.Fail<string>(DirectoryPathMessage(path, "编辑文件需要包含文件名的文件路径"));
        if (!File.Exists(path))
            return ToolResult.Fail<string>($"未找到文件: {path}。请先用 Read 核对路径。"
                + Environment.NewLine + PathAdvisor.Describe(path));

        try
        {
            var (original, format) = await TextFileCodec.ReadAllTextAsync(path, cancellationToken);
            var match = EditMatcher.Apply(original, old_string, new_string, replace_all);

            if (match.Count == 0)
                return ToolResult.Fail<string>(EditMatcher.DescribeMiss(original, old_string, path));
            if (old_string == new_string)
                return ToolResult.Fail<string>("old_string 与 new_string 相同，未做任何修改。");
            if (match.Count > 1 && !replace_all)
                return ToolResult.Fail<string>($"匹配到 {match.Count} 处，请扩大 old_string 上下文以唯一定位，或设置 replace_all=true。");

            await TextFileCodec.WriteAllTextAsync(path, match.Updated, format, cancellationToken);
            // 换行/缩进降级命中时明确告知，便于模型确认改的是同一处
            var degrade = match.Kind switch
            {
                EditMatchKind.LineEndingNormalized => "（按文件实际换行符匹配）",
                EditMatchKind.WhitespaceInsensitive => "（忽略缩进/行尾空白后唯一命中）",
                _ => string.Empty
            };
            return ToolResult.Ok<string>(
                $"已替换 {match.Count} 处{degrade}。\n{BuildEditContext(match.Updated, match.Index)}",
                $"path={path}; replaced={match.Count}");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Logger.Error("编辑文件异常", ex, path);
            return ToolResult.Fail<string>($"操作失败: {ex.Message}");
        }
    }

    /// <summary>
    /// 对同一文件按顺序批量应用多条精确替换（原子：任一条失败则整体不写入）。
    /// </summary>
    /// <param name="path">目标文件路径。</param>
    /// <param name="edits">替换操作列表。</param>
    /// <returns>批量替换结果。</returns>
    /// <param name="cancellationToken">取消令牌（用户中止回合时尽快停止长耗时操作）。</param>
    [Description("对同一文件原子批量执行多条精确字符串替换；任一条失败则整体不写入。edits 数组中每项为 {oldString, newString, replaceAll}，语义与 Edit 的 old_string/new_string/replace_all 一致。改动跨多个文件时用 BatchEdit 一次完成。")]
    public async Task<ToolResult<string>> MultiEditFileAsync(
        [Description("目标文件路径；相对路径基于工作区根目录")] string path,
        [Description("按顺序应用的替换列表；任一条失败则整体不写入")] IReadOnlyList<EditOperation> edits,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (await ConfirmOrBlockAsync(nameof(MultiEditFileAsync), path,
            new Dictionary<string, object?> { ["path"] = path, ["edits"] = edits }) is { } blocked)
        {
            return blocked;
        }

        if (edits == null || edits.Count == 0)
            return ToolResult.Fail<string>("edits 不能为空。");

        if (Directory.Exists(path))
            return ToolResult.Fail<string>(DirectoryPathMessage(path, "编辑文件需要包含文件名的文件路径"));
        if (!File.Exists(path))
            return ToolResult.Fail<string>($"未找到文件: {path}。请先用 Read 核对路径。"
                + Environment.NewLine + PathAdvisor.Describe(path));

        try
        {
            var (current, format) = await TextFileCodec.ReadAllTextAsync(path, cancellationToken);

            var editAnchorIndex = -1;

            for (var i = 0; i < edits.Count; i++)
            {
                var op = edits[i];
                var ordinal = i + 1;

                if (string.IsNullOrEmpty(op.OldString))
                    return ToolResult.Fail<string>($"第 {ordinal} 条失败：old_string 不能为空。");
                if (op.OldString == op.NewString)
                    return ToolResult.Fail<string>($"第 {ordinal} 条失败：old_string 与 new_string 相同。");

                var match = EditMatcher.Apply(current, op.OldString, op.NewString, op.ReplaceAll);
                if (match.Count == 0)
                    return ToolResult.Fail<string>($"第 {ordinal} 条失败：{EditMatcher.DescribeMiss(current, op.OldString, path)}");
                if (match.Count > 1 && !op.ReplaceAll)
                    return ToolResult.Fail<string>($"第 {ordinal} 条失败：匹配到 {match.Count} 处，请扩大上下文或设置 replaceAll=true。");

                if (i == 0)
                    editAnchorIndex = match.Index;
                current = match.Updated;
            }

            await TextFileCodec.WriteAllTextAsync(path, current, format, cancellationToken);
            return ToolResult.Ok<string>(
                $"已应用 {edits.Count} 条替换（换行按文件实际约定归一化）。\n{BuildEditContext(current, editAnchorIndex)}",
                $"path={path}; edits={edits.Count}");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Logger.Error("批量编辑文件异常", ex, path);
            return ToolResult.Fail<string>($"操作失败: {ex.Message}");
        }
    }

    /// <summary>
    /// 跨文件原子批量替换：全部校验通过才写盘，任一条失败则一个文件都不写。
    /// </summary>
    /// <param name="edits">跨文件替换列表，按出现顺序应用；同一 path 的多条依次作用于同一文件。</param>
    /// <param name="cancellationToken">取消令牌（用户中止回合时尽快停止长耗时操作）。</param>
    /// <returns>批量替换结果，按文件分节。</returns>
    [Description("跨文件批量精确替换：edits 每项为 {path, oldString, newString, replaceAll}，语义与 Edit 一致。先在内存里全线校验，全部通过才写盘——任一条校验失败则一个文件都不写；写盘阶段若某个文件失败，会如实报告已写入数量。同一批改动涉及多个文件时用它一次完成，不要逐个 Edit。")]
    public async Task<ToolResult<string>> BatchEditFilesAsync(
        [Description("跨文件替换列表；按出现顺序应用，path 相同的多条依次作用于同一文件")] IReadOnlyList<FileEditOperation> edits,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (edits is null || edits.Count == 0)
            return ToolResult.Fail<string>("edits 不能为空；单文件多处改动可用 MultiEdit。");

        // 1) 校验每条并解析路径，按路径首次出现顺序分组（同文件多条必须依次作用于同一份内容）
        var groups = new List<(string Path, List<FileEditOperation> Ops)>();
        // 路径去重口径随平台：Windows 不区分大小写，Linux/macOS 区分——
        // 统一用 OrdinalIgnoreCase 会把 A.txt 与 a.txt 合并成同一文件，第二条编辑会落到错误的目标上。
        var slots = new Dictionary<string, int>(
            OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        for (var i = 0; i < edits.Count; i++)
        {
            var op = edits[i];
            var ordinal = i + 1;
            if (op is null)
                return ToolResult.Fail<string>($"第 {ordinal} 条失败：操作项为空。");
            if (string.IsNullOrWhiteSpace(op.Path))
                return ToolResult.Fail<string>($"第 {ordinal} 条失败：path 不能为空。");
            if (string.IsNullOrEmpty(op.OldString))
                return ToolResult.Fail<string>($"第 {ordinal} 条失败：oldString 不能为空；如需创建/覆盖整个文件请用 Write。");
            if (op.OldString == op.NewString)
                return ToolResult.Fail<string>($"第 {ordinal} 条失败：oldString 与 newString 相同。");

            // 嵌套 path 不经过绑定层锚定，必须在这里按工作区根解析
            var fullPath = ResolveNestedPath(op.Path);
            if (!slots.TryGetValue(fullPath, out var slot))
            {
                slot = groups.Count;
                slots[fullPath] = slot;
                groups.Add((fullPath, new List<FileEditOperation>()));
            }
            groups[slot].Ops.Add(op);
        }

        // 2) 先在内存里把整批算完：任一条不成立就整体返回，磁盘一个字节都不动
        var pending = new List<(string Path, string Text, TextFileCodec.TextFileFormat Format, int Count, int Anchor)>();
        foreach (var (path, ops) in groups)
        {
            if (Directory.Exists(path))
                return ToolResult.Fail<string>(DirectoryPathMessage(path, "批量编辑需要包含文件名的文件路径"));
            if (!File.Exists(path))
                return ToolResult.Fail<string>($"未找到文件: {path}。请先用 Read 核对路径。"
                    + Environment.NewLine + PathAdvisor.Describe(path));

            var (current, format) = await TextFileCodec.ReadAllTextAsync(path, cancellationToken);
            var anchor = -1;
            foreach (var op in ops)
            {
                var match = EditMatcher.Apply(current, op.OldString, op.NewString, op.ReplaceAll);
                if (match.Count == 0)
                    return ToolResult.Fail<string>($"文件 {path} 失败：{EditMatcher.DescribeMiss(current, op.OldString, path)}");
                if (match.Count > 1 && !op.ReplaceAll)
                    return ToolResult.Fail<string>($"文件 {path} 失败：匹配到 {match.Count} 处，请扩大上下文或设置 replaceAll=true。");

                if (anchor < 0) anchor = match.Index;
                current = match.Updated;
            }

            pending.Add((path, current, format, ops.Count, anchor));
        }

        // 3) 逐目标确认：拒绝/计划模式下整批不写（此时仍未动磁盘）
        foreach (var item in pending)
        {
            if (await ConfirmOrBlockAsync(nameof(BatchEditFilesAsync), item.Path,
                new Dictionary<string, object?>
                {
                    ["path"] = item.Path,
                    ["edits"] = item.Count
                }) is { } blocked)
            {
                return blocked;
            }
        }

        // 4) 全部通过后统一写盘
        var written = 0;
        foreach (var item in pending)
        {
            try
            {
                await TextFileCodec.WriteAllTextAsync(item.Path, item.Text, item.Format, cancellationToken);
                written++;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                Logger.Error("批量编辑写盘失败", ex, item.Path);
                return ToolResult.Fail<string>(
                    $"已写入 {written}/{pending.Count} 个文件后失败：{item.Path} —— {ex.Message}。"
                    + "请用 Read 核对已写入文件的实际内容后再决定是否重试。");
            }
        }

        // 5) 结果按文件分节；只给前几个文件带变更上下文，整条上限 8000 字符
        var builder = new StringBuilder();
        builder.Append("已批量应用 ").Append(edits.Count).Append(" 条替换，涉及 ")
            .Append(pending.Count).Append(" 个文件（全部校验通过后才写盘）。");

        for (var i = 0; i < pending.Count; i++)
        {
            var item = pending[i];
            var head = $"\n[{i + 1}/{pending.Count}] {item.Path}（{item.Count} 条）";
            if (builder.Length + head.Length > BatchEditResultCharLimit)
            {
                builder.Append($"\n…（其余 {pending.Count - i} 个文件已写入，未列出；需要时用 Read 核对）");
                break;
            }

            builder.Append(head);
            if (i < BatchEditContextFiles)
            {
                var context = BuildEditContext(item.Text, item.Anchor);
                if (!string.IsNullOrEmpty(context) && builder.Length + context.Length <= BatchEditResultCharLimit)
                    builder.Append('\n').Append(context);
            }
        }

        return ToolResult.Ok<string>(builder.ToString(), $"files={pending.Count}; edits={edits.Count}");
    }

    /// <summary>BatchEdit 结果中带变更上下文的文件数（其余只列路径，控制结果体量）。</summary>
    private const int BatchEditContextFiles = 3;

    /// <summary>BatchEdit 结果正文的字符上限；超出后只列文件清单，避免一次批量打满本轮工具预算。</summary>
    private const int BatchEditResultCharLimit = 8_000;

    /// <summary>
    /// 生成变更位置前后若干行的上下文片段，供模型就地核对。
    /// </summary>
    private static string BuildEditContext(string text, int changeIndex, int radius = 2)
    {
        if (changeIndex < 0 || changeIndex > text.Length) return string.Empty;

        var lineNo = 0;
        for (var i = 0; i < changeIndex; i++)
        {
            if (text[i] == '\n') lineNo++;
        }

        var lines = text.Replace("\r\n", "\n").Split('\n');
        var start = Math.Max(0, lineNo - radius);
        var end = Math.Min(lines.Length - 1, lineNo + radius);

        var sb = new StringBuilder();
        for (var i = start; i <= end; i++)
        {
            // 单行截断：压缩过的 JS/CSS/JSON 常常一整行几万字符，
            // 原样带回会把工具结果顶爆，而模型需要的只是「改动落在哪一行」。
            var line = lines[i];
            if (line.Length > EditContextLineChars)
                line = line[..EditContextLineChars] + $"…（本行共 {line.Length:N0} 字符）";

            sb.Append(i == lineNo ? "> " : "  ");
            sb.Append(i + 1).Append(" | ").Append(line).Append('\n');
        }
        return sb.ToString().TrimEnd('\n');
    }

    /// <summary>变更上下文里单行最多带回的字符数（压缩产物常是超长单行）。</summary>
    private const int EditContextLineChars = 240;

    /// <summary>
    /// 获取文件或目录信息
    /// </summary>
    /// <param name="path">文件或目录路径</param>
    /// <returns>详细信息</returns>
    /// <param name="cancellationToken">取消令牌（用户中止回合时尽快停止长耗时操作）。</param>
    [Description("获取文件或目录的详细信息，包括大小、修改时间等")]
    public async Task<ToolResult<string>> GetFileInfoAsync(
        [Description("文件或目录路径；相对路径基于工作区根目录")] string path,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // 工作区外读取信息需确认
        if (await ConfirmOrBlockAsync(nameof(GetFileInfoAsync), path,
            new Dictionary<string, object?> { ["path"] = path }) is { } blocked)
        {
            return blocked;
        }

        try
        {
            if (File.Exists(path))
            {
                var fileInfo = new FileInfo(path);
                var output = new StringBuilder();
                output.AppendLine($"文件: {fileInfo.FullName}");
                output.AppendLine($"大小: {fileInfo.Length:N0} 字节");
                output.AppendLine($"创建时间: {fileInfo.CreationTime:yyyy-MM-dd HH:mm:ss}");
                output.AppendLine($"修改时间: {fileInfo.LastWriteTime:yyyy-MM-dd HH:mm:ss}");
                output.AppendLine($"扩展名: {fileInfo.Extension}");
                output.AppendLine($"属性: {fileInfo.Attributes}");
                return ToolResult.Ok<string>(output.ToString().TrimEnd());
            }
            else if (Directory.Exists(path))
            {
                var dirInfo = new DirectoryInfo(path);
                
                int fileCount = 0;
                try
                {
                    foreach (var _ in dirInfo.EnumerateFiles())
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        if (++fileCount >= 10000) break;
                    }
                }
                catch (UnauthorizedAccessException ex) { Logger.Debug($"访问被拒绝: {ex.Message}"); }
                catch (DirectoryNotFoundException ex) { Logger.Debug($"目录未找到: {ex.Message}"); }

                int dirCount = 0;
                try
                {
                    foreach (var _ in dirInfo.EnumerateDirectories())
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        if (++dirCount >= 10000) break;
                    }
                }
                catch (UnauthorizedAccessException ex) { Logger.Debug($"访问被拒绝: {ex.Message}"); }
                catch (DirectoryNotFoundException ex) { Logger.Debug($"目录未找到: {ex.Message}"); }

                var output = new StringBuilder();
                output.AppendLine($"目录: {dirInfo.FullName}");
                output.AppendLine($"文件数: {(fileCount >= 10000 ? "10000+" : fileCount.ToString())}");
                output.AppendLine($"子目录数: {(dirCount >= 10000 ? "10000+" : dirCount.ToString())}");
                output.AppendLine($"创建时间: {dirInfo.CreationTime:yyyy-MM-dd HH:mm:ss}");
                output.AppendLine($"修改时间: {dirInfo.LastWriteTime:yyyy-MM-dd HH:mm:ss}");
                return ToolResult.Ok<string>(output.ToString().TrimEnd());
            }
            else
            {
                return ToolResult.Fail<string>($"错误：路径不存在 ({path})");
            }
        }
        catch (DirectoryNotFoundException ex)
        {
            Logger.Error("获取信息异常：目录不存在", ex, path);
            return ToolResult.Fail<string>($"未找到目录: {path}。请检查路径是否正确。");
        }
        catch (UnauthorizedAccessException ex)
        {
            Logger.Error("获取信息异常：权限不足", ex, path);
            return ToolResult.Fail<string>($"无法访问路径: {path}，权限不足。请检查权限。");
        }
        catch (PathTooLongException ex)
        {
            Logger.Error("获取信息异常：路径过长", ex, path);
            return ToolResult.Fail<string>($"路径过长: {path}。请缩短路径或尝试其他路径。");
        }
        catch (ArgumentException ex)
        {
            Logger.Error("获取信息异常：路径无效", ex, path);
            return ToolResult.Fail<string>($"路径无效: {path}。{ex.Message}");
        }
        catch (IOException ex)
        {
            Logger.Error("获取信息异常：IO 错误", ex, path);
            return ToolResult.Fail<string>($"IO 错误: {path}。{ex.Message}");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Logger.Error("获取信息异常", ex, path);
            return ToolResult.Fail<string>($"操作失败: {ex.Message}");
        }
    }
}
