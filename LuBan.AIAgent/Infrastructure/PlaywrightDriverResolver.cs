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
*文件名： PlaywrightDriverResolver
*版本号： V1.0.0.0
*唯一标识：f2a7c1e4-3b6d-4c2a-9e1f-7a5b8d0c3e21
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/8/17
*描述：Playwright 驱动按需解析与安装，避免随应用分发约 100MB 的 Node 驱动
*
*=================================================
*修改标记
*修改时间：2026/8/17
*修改人： yswenli
*版本号： V1.0.0.0
*描述：Playwright 驱动按需解析与安装，避免随应用分发约 100MB 的 Node 驱动
*
*****************************************************************************/

namespace LuBan.AIAgent.Infrastructure;

/// <summary>
/// Playwright 驱动解析器：优先使用应用程序旁的 .playwright 目录；
/// 不存在时从 nuget.org 下载对应版本的 Microsoft.Playwright 包，
/// 将驱动释放到用户目录缓存（~/.luban-agent/playwright-driver/{version}），
/// 并通过 PLAYWRIGHT_DRIVER_SEARCH_PATH 指向该目录。
/// </summary>
public static class PlaywrightDriverResolver
{
    private static readonly SemaphoreSlim _gate = new(1, 1);
    private static readonly SemaphoreSlim _browserInstallGate = new(1, 1);
    private static string? _resolvedDriverRoot;

    private static readonly HttpClient _http = new()
    {
        Timeout = TimeSpan.FromMinutes(10)
    };

    static PlaywrightDriverResolver()
    {
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("luban-agent-cli");
    }

    /// <summary>
    /// 当前引用的 Microsoft.Playwright 版本（如 1.62.0）。
    /// </summary>
    public static string PlaywrightVersion =>
        typeof(Playwright).Assembly.GetName().Version?.ToString(3) ?? "1.62.0";

    /// <summary>
    /// 确保 Playwright 驱动可用，返回驱动根目录（其下含 .playwright 子目录）。
    /// </summary>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>驱动根目录。</returns>
    /// <exception cref="InvalidOperationException">驱动下载或释放失败时抛出。</exception>
    public static async Task<string> EnsureDriverAsync(CancellationToken cancellationToken = default)
    {
        if (_resolvedDriverRoot != null)
        {
            return _resolvedDriverRoot;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (_resolvedDriverRoot != null)
            {
                return _resolvedDriverRoot;
            }

            // 1. 应用程序旁已带驱动（开发/自包含场景），无需任何处理
            var baseDir = AppContext.BaseDirectory;
            if (IsUsableDriverRoot(baseDir))
            {
                _resolvedDriverRoot = baseDir;
                return _resolvedDriverRoot;
            }

            // 2. 用户目录缓存
            var driverRoot = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                ".luban-agent", "playwright-driver", PlaywrightVersion);

            if (!IsUsableDriverRoot(driverRoot))
            {
                await DownloadDriverAsync(driverRoot, cancellationToken);
            }

            if (!IsUsableDriverRoot(driverRoot))
            {
                throw new InvalidOperationException($"Playwright 驱动释放后校验失败: {driverRoot}");
            }

            Environment.SetEnvironmentVariable("PLAYWRIGHT_DRIVER_SEARCH_PATH", driverRoot);
            _resolvedDriverRoot = driverRoot;
            Logger.Info($"Playwright 驱动已就绪: {driverRoot}");
            return driverRoot;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// 获取"安装浏览器"的操作提示（驱动就绪后给出可直接执行的命令）。
    /// </summary>
    public static string GetInstallBrowsersHint()
    {
        if (_resolvedDriverRoot != null)
        {
            var node = GetNodePath(_resolvedDriverRoot);
            var cli = Path.Combine(_resolvedDriverRoot, ".playwright", "package", "cli.js");
            return $"\"{node}\" \"{cli}\" install chromium";
        }
        return $"npx playwright@{PlaywrightVersion} install chromium";
    }

    private static bool IsValidDriverRoot(string root)
    {
        return File.Exists(Path.Combine(root, ".playwright", "package", "cli.js"))
            && File.Exists(GetNodePath(root));
    }

    /// <summary>
    /// 驱动文件完整且包版本与当前 Microsoft.Playwright 程序集一致。
    /// </summary>
    /// <remarks>
    /// 应用旁可能残留旧版本 .playwright：只看 cli.js 存在会误判为可用，
    /// 随后按旧驱动的 browsers.json 安装浏览器。package.json 缺失时保持兼容，
    /// 按可用处理。
    /// </remarks>
    private static bool IsUsableDriverRoot(string root)
    {
        if (!IsValidDriverRoot(root)) return false;
        var packageJson = Path.Combine(root, ".playwright", "package", "package.json");
        if (!File.Exists(packageJson)) return true;

        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(packageJson));
            var version = document.RootElement.TryGetProperty("version", out var value)
                ? value.GetString()
                : null;
            return string.IsNullOrWhiteSpace(version)
                || string.Equals(version, PlaywrightVersion, StringComparison.OrdinalIgnoreCase);
        }
        catch (JsonException)
        {
            // 损坏的 package.json 不阻断启动；后续 Launch 会给出真实错误
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 文件被占用/无权限：沿用文件存在性判断，避免环境检测把宿主整体打挂
            return true;
        }
    }

    private static string GetNodePath(string root)
    {
        var (platformId, nodeExe) = GetPlatformNode();
        return Path.Combine(root, ".playwright", "node", platformId, nodeExe);
    }

    private static (string PlatformId, string NodeExe) GetPlatformNode()
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return ("win32_x64", "node.exe");
        }
        if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            return (RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "darwin-arm64" : "darwin-x64", "node");
        }
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
        {
            return (RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "linux-arm64" : "linux-x64", "node");
        }
        throw new InvalidOperationException("当前操作系统不支持 Playwright 驱动自动安装");
    }

    private static async Task DownloadDriverAsync(string driverRoot, CancellationToken cancellationToken)
    {
        // 先释放到临时目录，完成后原子移动，避免中断留下半成品
        var staging = driverRoot.TrimEnd(Path.DirectorySeparatorChar) + ".staging-" + Guid.NewGuid().ToString("N")[..8];
        var nupkgPath = Path.Combine(Path.GetTempPath(), $"microsoft.playwright.{PlaywrightVersion}.{Guid.NewGuid():N}.nupkg");

        try
        {
            var url = $"https://api.nuget.org/v3-flatcontainer/microsoft.playwright/{PlaywrightVersion}/microsoft.playwright.{PlaywrightVersion}.nupkg";
            Logger.Info($"正在下载 Playwright 驱动: {url}");
            var bytes = await _http.GetByteArrayAsync(url, cancellationToken);
            await File.WriteAllBytesAsync(nupkgPath, bytes, cancellationToken);

            var (platformId, nodeExe) = GetPlatformNode();
            var nodePrefix = $".playwright/node/{platformId}/";
            const string packagePrefix = ".playwright/package/";

            using (var zip = ZipFile.OpenRead(nupkgPath))
            {
                foreach (var entry in zip.Entries)
                {
                    var name = entry.FullName.Replace('\\', '/');
                    var isNeeded = name.StartsWith(nodePrefix, StringComparison.OrdinalIgnoreCase)
                        || name.StartsWith(packagePrefix, StringComparison.OrdinalIgnoreCase)
                        || name.Equals(".playwright/node/LICENSE", StringComparison.OrdinalIgnoreCase);
                    if (!isNeeded || string.IsNullOrEmpty(entry.Name))
                    {
                        continue;
                    }

                    var dest = Path.Combine(staging, name.Replace('/', Path.DirectorySeparatorChar));
                    Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                    entry.ExtractToFile(dest, overwrite: true);

                    // zip 不保留 unix 可执行位，linux/osx 下补赋权
                    if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows) && entry.Name == nodeExe)
                    {
                        File.SetUnixFileMode(dest, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
                            | UnixFileMode.GroupRead | UnixFileMode.GroupExecute
                            | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
                    }
                }
            }

            if (Directory.Exists(driverRoot))
            {
                Directory.Delete(driverRoot, recursive: true);
            }
            Directory.CreateDirectory(Path.GetDirectoryName(driverRoot)!);
            Directory.Move(staging, driverRoot);
        }
        catch (Exception ex) when (ex is not InvalidOperationException)
        {
            Logger.Error("Playwright 驱动下载失败", ex, driverRoot);
            throw new InvalidOperationException(
                $"Playwright 驱动自动安装失败: {ex.Message}\n\n可手动下载 https://www.nuget.org/packages/Microsoft.Playwright/{PlaywrightVersion} 的 nupkg，" +
                $"将其中的 .playwright 目录释放到: {driverRoot}", ex);
        }
        finally
        {
            try { if (File.Exists(nupkgPath)) File.Delete(nupkgPath); } catch { }
            try { if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true); } catch { }
        }
    }

    /// <summary>
    /// 不触发下载地返回已存在的驱动根目录。
    /// </summary>
    /// <remarks>
    /// 环境自检必须无副作用：驱动缺失时返回 null，由调用方提示“安装驱动”，
    /// 不能在这里调用 <see cref="EnsureDriverAsync"/>（会下载约 100MB 的驱动包）。
    /// </remarks>
    /// <returns>驱动根目录；不存在或文件不完整时为 null。</returns>
    public static string? TryGetExistingDriverRoot()
    {
        if (_resolvedDriverRoot is { } resolved && IsUsableDriverRoot(resolved))
        {
            return resolved;
        }

        var candidates = new List<string>();
        var searchPath = Environment.GetEnvironmentVariable("PLAYWRIGHT_DRIVER_SEARCH_PATH");
        if (!string.IsNullOrWhiteSpace(searchPath))
        {
            candidates.Add(searchPath.Trim());
        }

        candidates.Add(AppContext.BaseDirectory);
        candidates.Add(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".luban-agent", "playwright-driver", PlaywrightVersion));

        foreach (var candidate in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (IsUsableDriverRoot(candidate))
            {
                _resolvedDriverRoot = candidate;
                return candidate;
            }
        }

        return null;
    }

    /// <summary>
    /// 读取当前驱动要求的浏览器 revision 与实际安装状态。
    /// </summary>
    /// <param name="engine">浏览器引擎：chromium / firefox / webkit。</param>
    /// <param name="headless">是否按无头模式检查；chromium 会同时检查 headless shell。</param>
    /// <returns>浏览器状态；驱动未就绪时 <see cref="PlaywrightBrowserState.DriverReady"/> 为 false。</returns>
    public static PlaywrightBrowserState GetBrowserState(string engine = "chromium", bool headless = true)
    {
        engine = NormalizeEngine(engine);
        var driverRoot = TryGetExistingDriverRoot();
        if (driverRoot is null)
        {
            return new PlaywrightBrowserState(false, null, engine, null, null, false, null, Array.Empty<string>());
        }

        var revisions = ReadBrowserRevisions(driverRoot);
        var primaryName = engine == "chromium" ? "chromium" : engine;
        if (!revisions.TryGetValue(primaryName, out var primary))
        {
            return new PlaywrightBrowserState(true, driverRoot, engine, null, null, false, null, Array.Empty<string>());
        }

        var expected = BuildExpectedBrowserPaths(revisions, primary, engine, headless);
        var missing = expected.Where(path => !PathExists(path)).ToList();
        var executable = expected.FirstOrDefault(PathExists);
        return new PlaywrightBrowserState(
            true,
            driverRoot,
            engine,
            primary.Revision,
            primary.BrowserVersion,
            expected.Count > 0 && missing.Count == 0,
            executable,
            missing);
    }

    /// <summary>
    /// 安装 Playwright 浏览器（chromium / firefox / webkit）。
    /// </summary>
    /// <remarks>
    /// 统一通过驱动自带的 node + cli.js 执行，不依赖系统安装 Node。
    /// 首次安装 Chromium 约 150MB，输出按行回调给宿主环境页。
    /// </remarks>
    /// <param name="engine">浏览器引擎。</param>
    /// <param name="progress">安装输出回调。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    public static async Task InstallBrowsersAsync(
        string engine = "chromium",
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        engine = NormalizeEngine(engine);
        var driverRoot = await EnsureDriverAsync(cancellationToken).ConfigureAwait(false);
        var node = GetNodePath(driverRoot);
        var cli = Path.Combine(driverRoot, ".playwright", "package", "cli.js");
        if (!File.Exists(node) || !File.Exists(cli))
        {
            throw new InvalidOperationException($"Playwright 驱动不完整，无法安装浏览器: {driverRoot}");
        }

        await _browserInstallGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var startInfo = new ProcessStartInfo(node)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            startInfo.ArgumentList.Add(cli);
            startInfo.ArgumentList.Add("install");
            startInfo.ArgumentList.Add(engine);

            var recent = new ConcurrentQueue<string>();
            void Report(string? line)
            {
                if (string.IsNullOrWhiteSpace(line)) return;
                recent.Enqueue(line);
                while (recent.Count > 20 && recent.TryDequeue(out _)) { }
                progress?.Report(line);
            }

            using var process = new Process { StartInfo = startInfo };
            process.OutputDataReceived += (_, args) => Report(args.Data);
            process.ErrorDataReceived += (_, args) => Report(args.Data);
            if (!process.Start())
            {
                throw new InvalidOperationException("Playwright 浏览器安装进程启动失败");
            }

            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            try
            {
                await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                try { process.Kill(entireProcessTree: true); } catch { }
                throw;
            }

            if (process.ExitCode != 0)
            {
                var tail = string.Join(Environment.NewLine, recent.TakeLast(8));
                throw new InvalidOperationException(
                    $"Playwright 浏览器安装失败（退出码 {process.ExitCode}）。{Environment.NewLine}{tail}");
            }
        }
        finally
        {
            _browserInstallGate.Release();
        }
    }

    /// <summary>浏览器安装目录：优先 PLAYWRIGHT_BROWSERS_PATH，否则按平台默认。</summary>
    private static string GetBrowsersRoot()
    {
        var configured = Environment.GetEnvironmentVariable("PLAYWRIGHT_BROWSERS_PATH");
        if (!string.IsNullOrWhiteSpace(configured)) return configured.Trim();
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ms-playwright");
        }

        if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "Library", "Caches", "ms-playwright");
        }

        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".cache", "ms-playwright");
    }

    private static List<string> BuildExpectedBrowserPaths(
        IReadOnlyDictionary<string, BrowserRevision> revisions,
        BrowserRevision primary,
        string engine,
        bool headless)
    {
        var root = GetBrowsersRoot();
        var paths = new List<string>();
        if (engine == "chromium")
        {
            paths.Add(ChromiumExecutable(root, primary.Revision));
            if (headless && revisions.TryGetValue("chromium-headless-shell", out var shell))
            {
                paths.Add(ChromiumHeadlessShellExecutable(root, shell.Revision));
            }
            return paths;
        }

        var directory = Path.Combine(root, $"{engine}-{primary.Revision}");
        paths.Add(directory);
        return paths;
    }

    private static string ChromiumExecutable(string root, string revision)
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return Path.Combine(root, $"chromium-{revision}", "chrome-win64", "chrome.exe");
        }

        if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            return Path.Combine(root, $"chromium-{revision}", "chrome-mac", "Chromium.app", "Contents", "MacOS", "Chromium");
        }

        return Path.Combine(root, $"chromium-{revision}", "chrome-linux", "chrome");
    }

    private static string ChromiumHeadlessShellExecutable(string root, string revision)
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return Path.Combine(root, $"chromium_headless_shell-{revision}", "chrome-headless-shell-win64", "chrome-headless-shell.exe");
        }

        if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            var arch = RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "arm64" : "x64";
            return Path.Combine(root, $"chromium_headless_shell-{revision}", $"chrome-headless-shell-mac-{arch}", "chrome-headless-shell");
        }

        return Path.Combine(root, $"chromium_headless_shell-{revision}", "chrome-headless-shell-linux64", "chrome-headless-shell");
    }

    private static bool PathExists(string path) => File.Exists(path) || Directory.Exists(path);

    private static IReadOnlyDictionary<string, BrowserRevision> ReadBrowserRevisions(string driverRoot)
    {
        var result = new Dictionary<string, BrowserRevision>(StringComparer.OrdinalIgnoreCase);
        var path = Path.Combine(driverRoot, ".playwright", "package", "browsers.json");
        if (!File.Exists(path)) return result;

        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            if (!document.RootElement.TryGetProperty("browsers", out var browsers)
                || browsers.ValueKind != JsonValueKind.Array)
            {
                return result;
            }

            foreach (var browser in browsers.EnumerateArray())
            {
                var name = browser.TryGetProperty("name", out var nameElement) ? nameElement.GetString() : null;
                var revision = browser.TryGetProperty("revision", out var revisionElement) ? revisionElement.GetString() : null;
                if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(revision)) continue;
                var version = browser.TryGetProperty("browserVersion", out var versionElement)
                    ? versionElement.GetString()
                    : null;
                result[name] = new BrowserRevision(revision, version);
            }
        }
        catch (JsonException ex)
        {
            Logger.Warn($"Playwright browsers.json 解析失败: {ex.Message}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Logger.Warn($"Playwright browsers.json 读取失败: {ex.Message}");
        }

        return result;
    }

    private static string NormalizeEngine(string? engine)
    {
        var value = string.IsNullOrWhiteSpace(engine) ? "chromium" : engine.Trim().ToLowerInvariant();
        return value is "chromium" or "firefox" or "webkit"
            ? value
            : throw new InvalidOperationException($"不支持的浏览器引擎: {engine}");
    }

    private sealed record BrowserRevision(string Revision, string? BrowserVersion);
}
