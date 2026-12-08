/****************************************************************************
  _           ____                ______                     __          __        _
 | |         |  _ \              |  ____|                    \ \        / /       | |
 | |    _   _| |_) | __ _ _ __   | |__| |__ _ __ _ __ ___   __\ \  /\  / /__  _ __| | __
 | |   | | | |  _ < / _` | '_ \  |  __|  __/ _` | '_ ` _ \ / _ \ \/  \/ / _ \| '__| |/ /
 | |___| |_| | |_) | (_| | | | |_| |  | | | (_| | | | | | |  __/\  /\  / (_) | |  |   <
 |______\__,_|____/ \__,_|_| |_(_)_|  |_|  \__,_|_| |_| |_|\___| \/  \/ \___/|_|  |_|\_\
*Copyright @ yswenli All Rights Reserved.
*CLR版本： .net10.0
*命名空间：LuBan.XTestProject
*文件名： FileSystemGuidanceUnitTest
*描述：路径不存在时的候选提示、Grep 忽略产物目录
*
*****************************************************************************/

using LuBan.AIAgent.Abstractions;
using LuBan.AIAgent.Configuration;
using LuBan.AIAgent.Tools.FileSystem;

using Microsoft.Extensions.Options;

namespace LuBan.XTestProject;

/// <summary>
/// 文件工具的可操作提示：路径不存在时给候选、Grep 默认跳过产物目录并如实告知。
/// </summary>
[TestClass]
public class FileSystemGuidanceUnitTest
{
    private static string _root = null!;
    private static FileSystemToolGroup _group = null!;

    [ClassInitialize]
    public static void Setup(TestContext _)
    {
        _root = Path.Combine(Path.GetTempPath(), "luban-fs-guidance-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);

        var options = Options.Create(new LuBanAgentOptions
        {
            Tools = new ToolGroupOptions
            {
                FileSystem = new FileSystemToolOptions { Enabled = true, AllowedRoots = new List<string> { _root } }
            }
        });
        var ctx = new ToolConfirmationContext
        {
            Callback = (_, _) => Task.FromResult(ConfirmResult.Allow),
            WorkspacePathChecker = _ => true
        };
        _group = new FileSystemToolGroup(new ToolConfirmationService(ctx, options));
    }

    [ClassCleanup]
    public static void Cleanup()
    {
        try { if (Directory.Exists(_root)) Directory.Delete(_root, true); } catch { }
    }

    [TestInitialize]
    public void Reset()
    {
        foreach (var dir in Directory.GetDirectories(_root))
        {
            Directory.Delete(dir, true);
        }

        foreach (var file in Directory.GetFiles(_root))
        {
            File.Delete(file);
        }
    }

    /// <summary>同目录存在、只是文件名拼错：回执要给出最接近的条目。</summary>
    [TestMethod]
    public async Task ReadFileAsync_MissingFile_ReportsSimilarEntry()
    {
        var stores = Path.Combine(_root, "stores");
        Directory.CreateDirectory(stores);
        await File.WriteAllTextAsync(Path.Combine(stores, "app.ts"), "export const a = 1;");

        var result = await _group.ReadFileAsync(Path.Combine(stores, "appp.ts"));

        Assert.IsFalse(result.IsSuccess);
        StringAssert.Contains(result.Message!, "最接近的条目");
        StringAssert.Contains(result.Message!, "app.ts");
    }

    /// <summary>中间目录不存在：回执要说明缺的是哪一段，并列出最近存在目录的子目录。</summary>
    [TestMethod]
    public async Task ReadFileAsync_MissingDirectory_ListsExistingSubdirectories()
    {
        var core = Path.Combine(_root, "LubanAgentCore");
        Directory.CreateDirectory(Path.Combine(core, "Configuration"));

        var result = await _group.ReadFileAsync(Path.Combine(core, "ModelCapabilities", "ModelCapabilityCache.cs"));

        Assert.IsFalse(result.IsSuccess);
        StringAssert.Contains(result.Message!, "不存在的部分是");
        StringAssert.Contains(result.Message!, "Configuration");
    }

    /// <summary>父目录对、子目录错（真机最常见）：要指向文件真实所在目录。</summary>
    [TestMethod]
    public async Task ReadFileAsync_WrongSubdirectory_PointsToRealLocation()
    {
        var core = Path.Combine(_root, "LubanAgentCore");
        Directory.CreateDirectory(Path.Combine(core, "Services"));
        Directory.CreateDirectory(Path.Combine(core, "Configuration"));
        await File.WriteAllTextAsync(Path.Combine(core, "Configuration", "UserContextRegistry.cs"), "x");

        var result = await _group.ReadFileAsync(Path.Combine(core, "Services", "UserContextRegistry.cs"));

        Assert.IsFalse(result.IsSuccess);
        StringAssert.Contains(result.Message!, "实际位于");
        StringAssert.Contains(result.Message!, Path.Combine("Configuration", "UserContextRegistry.cs"));
    }

    /// <summary>LS 不存在的目录时同样给候选。</summary>
    [TestMethod]
    public async Task ListDirectoryAsync_MissingDir_ReportsExistingSubdirectories()
    {
        var core = Path.Combine(_root, "LubanAgentCore");
        Directory.CreateDirectory(Path.Combine(core, "Configuration"));

        var result = await _group.ListDirectoryAsync(Path.Combine(core, "Services"));

        Assert.IsFalse(result.IsSuccess);
        StringAssert.Contains(result.Message!, "Configuration");
    }

    /// <summary>Grep 默认跳过 wwwroot 等产物目录，并在结果里标注跳过了多少。</summary>
    [TestMethod]
    public async Task GrepAsync_SkipsProductDirectories_AndReports()
    {
        var src = Path.Combine(_root, "src");
        var wwwroot = Path.Combine(_root, "wwwroot", "assets");
        Directory.CreateDirectory(src);
        Directory.CreateDirectory(wwwroot);
        await File.WriteAllTextAsync(Path.Combine(src, "a.cs"), "// needle\n");
        await File.WriteAllTextAsync(Path.Combine(wwwroot, "app.js"), "var needle=1;\n");

        var result = await _group.GrepAsync(_root, "needle");

        Assert.IsTrue(result.IsSuccess);
        StringAssert.Contains(result.Data!, "a.cs");
        Assert.IsFalse(result.Data!.Contains("app.js"), "产物目录里的文件不应出现在命中结果里");
        StringAssert.Contains(result.Data, "产物/依赖目录");
    }
}