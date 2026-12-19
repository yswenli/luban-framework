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
*文件名： EditToolUnitTest
*创建时间：2026/10/9
*描述：验证 EditFileAsync / MultiEditFileAsync 精确替换语义
*****************************************************************************/
using LuBan.AIAgent.Abstractions;
using LuBan.AIAgent.Configuration;
using LuBan.AIAgent.Tools;
using LuBan.AIAgent.Tools.FileSystem;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using System.Text.Json;

namespace LuBan.XTestProject;

[TestClass]
public class EditToolUnitTest
{
    private static string _root = null!;
    private static FileSystemToolGroup _group = null!;

    [ClassInitialize]
    public static void Setup(TestContext context)
    {
        _root = Path.Combine(Path.GetTempPath(), "luban-edit-" + Guid.NewGuid().ToString("N"));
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

    private string Write(string name, string content)
    {
        var p = Path.Combine(_root, name);
        File.WriteAllText(p, content);
        return p;
    }

    [TestMethod]
    public async Task EditFileAsync_SingleMatch_ReplacesAndWrites()
    {
        var p = Write("a.txt", "hello world");

        var result = await _group.EditFileAsync(p, "world", "luban");

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual("hello luban", File.ReadAllText(p));
    }

    [TestMethod]
    public async Task EditFileAsync_NoMatch_ReturnsFail()
    {
        var p = Write("b.txt", "abc");
        var result = await _group.EditFileAsync(p, "zzz", "y");
        Assert.IsFalse(result.IsSuccess);
        StringAssert.Contains(result.Message!, "未找到匹配");
        Assert.AreEqual("abc", File.ReadAllText(p));
    }

    [TestMethod]
    public async Task EditFileAsync_MultipleMatches_WithoutReplaceAll_ReturnsFail()
    {
        var p = Write("c.txt", "x x x");
        var result = await _group.EditFileAsync(p, "x", "y");
        Assert.IsFalse(result.IsSuccess);
        StringAssert.Contains(result.Message!, "replace_all");
        Assert.AreEqual("x x x", File.ReadAllText(p));
    }

    [TestMethod]
    public async Task EditFileAsync_MultipleMatches_WithReplaceAll_ReplacesAll()
    {
        var p = Write("d.txt", "x x x");
        var result = await _group.EditFileAsync(p, "x", "y", replace_all: true);
        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual("y y y", File.ReadAllText(p));
    }

    [TestMethod]
    public async Task EditFileAsync_EmptyOldString_ReturnsFail()
    {
        var p = Write("e.txt", "abc");
        var result = await _group.EditFileAsync(p, "", "y");
        Assert.IsFalse(result.IsSuccess);
        StringAssert.Contains(result.Message!, "old_string 不能为空");
    }

    [TestMethod]
    public async Task MultiEditFileAsync_AllValid_AppliesAtomically()
    {
        var p = Write("m1.txt", "aaa bbb");
        var edits = new List<EditOperation>
        {
            new() { OldString = "aaa", NewString = "111" },
            new() { OldString = "bbb", NewString = "222" }
        };

        var result = await _group.MultiEditFileAsync(p, edits);

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual("111 222", File.ReadAllText(p));
    }

    [TestMethod]
    public async Task MultiEditFileAsync_AnyInvalid_WritesNothing()
    {
        var p = Write("m2.txt", "aaa bbb");
        var edits = new List<EditOperation>
        {
            new() { OldString = "aaa", NewString = "111" },
            new() { OldString = "zzz", NewString = "999" }
        };

        var result = await _group.MultiEditFileAsync(p, edits);

        Assert.IsFalse(result.IsSuccess);
        StringAssert.Contains(result.Message!, "第 2 条");
        Assert.AreEqual("aaa bbb", File.ReadAllText(p));
    }

    [TestMethod]
    public async Task EditFileAsync_Success_ReturnsContext()
    {
        var p = Write("ctx.txt", "line1\nline2\nTARGET\nline4\nline5");

        var result = await _group.EditFileAsync(p, "TARGET", "REPLACED");

        Assert.IsTrue(result.IsSuccess);
        StringAssert.Contains(result.Data!, "> 3 | REPLACED");
        StringAssert.Contains(result.Data!, "line2");
        StringAssert.Contains(result.Data!, "line4");
    }

    [TestMethod]
    public async Task EditFileAsync_OldEqualsNew_ReturnsFail()
    {
        var p = Write("same.txt", "abc");
        var result = await _group.EditFileAsync(p, "abc", "abc");
        Assert.IsFalse(result.IsSuccess);
        Assert.AreEqual("abc", File.ReadAllText(p));
    }

    [TestMethod]
    public async Task EditFileAsync_PreservesUtf8Bom()
    {
        var p = Path.Combine(_root, "bom.txt");
        await File.WriteAllBytesAsync(p, new byte[] { 0xEF, 0xBB, 0xBF }
            .Concat(System.Text.Encoding.UTF8.GetBytes("hello world")).ToArray());

        var result = await _group.EditFileAsync(p, "world", "luban");

        Assert.IsTrue(result.IsSuccess);
        var bytes = await File.ReadAllBytesAsync(p);
        CollectionAssert.AreEqual(new byte[] { 0xEF, 0xBB, 0xBF }, bytes[..3]);
        Assert.AreEqual("hello luban", File.ReadAllText(p));
    }

    /// <summary>
    /// 回归：MultiEdit 的对象数组参数必须能经真实 AIFunctionFactory 绑定路径（含生产环境
    /// BuildTools 施加的 RequiredArgumentGuardAIFunction 包装）完成 JsonElement 数组 →
    /// IReadOnlyList&lt;EditOperation&gt; 的转换并落盘。
    /// </summary>
    [TestMethod]
    public async Task MultiEditFileAsync_ViaAIFunctionFactory_BindsObjectArray()
    {
        var p = Write("bind.txt", "aaa bbb ccc");
        var tool = BuildProductionMultiEditFunction();

        // 模拟模型经 JSON 传入的对象数组（与运行时一致，为 JsonElement 数组而非 CLR 对象）。
        var edits = JsonDocument.Parse(
            """[{"oldString":"aaa","newString":"111"},{"oldString":"ccc","newString":"333"}]""").RootElement.Clone();

        var result = await tool.InvokeAsync(new AIFunctionArguments(new Dictionary<string, object?>
        {
            ["path"] = p,
            ["edits"] = edits
        }), CancellationToken.None);

        var json = JsonSerializer.Deserialize<JsonElement>(JsonSerializer.Serialize(result));
        Assert.IsTrue(json.TryGetProperty("isSuccess", out var s) && s.ValueKind == JsonValueKind.True,
            json.ToString());
        Assert.AreEqual("111 bbb 333", File.ReadAllText(p));
    }

    /// <summary>
    /// CRLF 文件 + 模型按 LF 给出的 old_string：应命中，并把 new_string 也按 CRLF 写回
    /// （否则会在 CRLF 文件里留下裸 LF，下一次编辑又匹配失败）。
    /// </summary>
    [TestMethod]
    public async Task EditFileAsync_CrlfFileWithLfOldString_MatchesAndKeepsCrlf()
    {
        var p = Path.Combine(_root, "crlf.txt");
        await File.WriteAllTextAsync(p, "line1\r\nline2\r\nline3\r\n");

        // 模型按 LF 给出 old_string / new_string
        var result = await _group.EditFileAsync(p, "line1\nline2", "line1\nCHANGED");

        Assert.IsTrue(result.IsSuccess, result.Message);
        StringAssert.Contains(result.Data!, "按文件实际换行符匹配");

        var text = await File.ReadAllTextAsync(p);
        StringAssert.Contains(text, "line1\r\nCHANGED\r\nline3");
        Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(text, "(?<!\r)\n"),
            "写回后不应出现裸 LF（会与文件既有 CRLF 混用）");
    }

    /// <summary>
    /// 缩进比原文少 2 格：唯一命中时接受，并按原文缩进对齐新文本（真机：Chat.tsx 连续 3 次编辑失败）。
    /// </summary>
    [TestMethod]
    public async Task EditFileAsync_IndentMismatch_UniqueMatchAppliesWithActualIndent()
    {
        var p = Path.Combine(_root, "indent.txt");
        await File.WriteAllTextAsync(p, "<span\r\n                      class=\"pill\"\r\n                    >text</span>\r\n");

        // 模型少写 2 格缩进（也用了 LF）
        var result = await _group.EditFileAsync(
            p,
            "<span\n                    class=\"pill\"\n                  >text</span>",
            "<span\n                    class=\"pill\"\n                  >ICON text</span>");

        Assert.IsTrue(result.IsSuccess, result.Message);
        StringAssert.Contains(result.Data!, "忽略缩进");

        var text = await File.ReadAllTextAsync(p);
        StringAssert.Contains(text, "                      class=\"pill\"", "命中行的原缩进应保持 22 空格");
        StringAssert.Contains(text, "                    >ICON text</span>", "插入内容应按真实缩进对齐");
    }

    /// <summary>完全对不上时不写文件，并回传最接近的候选行与缩进，供模型直接复制。</summary>
    [TestMethod]
    public async Task EditFileAsync_NoMatch_ReportsNearestCandidate()
    {
        var p = Path.Combine(_root, "miss.txt");
        await File.WriteAllTextAsync(p, "line1\r\n  target-line\r\nline3\r\n");

        var result = await _group.EditFileAsync(p, "target-line-typo", "x");

        Assert.IsFalse(result.IsSuccess);
        StringAssert.Contains(result.Message!, "换行符 CRLF");
        StringAssert.Contains(result.Message!, "最接近的候选");
        StringAssert.Contains(result.Message!, "target-line");
        StringAssert.Contains(result.Message!, "缩进 2 空格");
        Assert.AreEqual("line1\r\n  target-line\r\nline3\r\n", await File.ReadAllTextAsync(p));
    }

    /// <summary>
    /// 模型把整段连末尾换行一起复制：匹配时忽略这个多余换行，替换后也不能多出空行。
    /// </summary>
    [TestMethod]
    public async Task EditFileAsync_TrailingNewlineInOldString_DoesNotAddBlankLine()
    {
        var p = Path.Combine(_root, "trailing.txt");
        await File.WriteAllTextAsync(p, "line1\r\nline2\r\nline3\r\n");

        var result = await _group.EditFileAsync(p, "line1\nline2\n", "X\n");

        Assert.IsTrue(result.IsSuccess, result.Message);
        Assert.AreEqual("X\r\nline3\r\n", await File.ReadAllTextAsync(p));
    }

    /// <summary>
    /// 复刻生产路径：FileSystemToolPlugin.GetTools（内部 AIFunctionFactoryHelper → AIFunctionFactory）
    /// 产出 MultiEdit 工具，再套 LuBanAgentFactory.BuildTools 施加的 RequiredArgumentGuardAIFunction。
    /// </summary>
    private static AIFunction BuildProductionMultiEditFunction()
    {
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
        var provider = new StubServiceProvider(new Dictionary<Type, object>
        {
            [typeof(IToolConfirmationService)] = new ToolConfirmationService(ctx, options),
            [typeof(IOptions<LuBanAgentOptions>)] = options
        });

        var plugin = new FileSystemToolPlugin(options);
        // 生产工具名由 AIFunctionFactory 生成：剥离方法名的 "Async" 后缀（MultiEditFileAsync → MultiEditFile）。
        var inner = plugin.GetTools(provider.AsDiContainer()).Single(t => t.Name == "MultiEdit");
        return new RequiredArgumentGuardAIFunction(inner);
    }

    /// <summary>
    /// 生产路径注册校验：BatchEdit 必须能由 AIFunctionFactory 生成 schema（edits 为对象数组），
    /// 否则模型看不到这个工具，方案 C 等于没落地。
    /// </summary>
    [TestMethod]
    public void BatchEdit_ProductionSchema_ExposesEditsArray()
    {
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
        var provider = new StubServiceProvider(new Dictionary<Type, object>
        {
            [typeof(IToolConfirmationService)] = new ToolConfirmationService(ctx, options),
            [typeof(IOptions<LuBanAgentOptions>)] = options
        });

        var tools = new FileSystemToolPlugin(options).GetTools(provider.AsDiContainer());
        var batch = tools.Single(t => t.Name == "BatchEdit");
        var schema = batch.JsonSchema.GetRawText();

        StringAssert.Contains(schema, "edits", schema);
        StringAssert.Contains(schema, "\"path\"", schema);
        StringAssert.Contains(schema, "oldString", schema);
        StringAssert.Contains(schema, "newString", schema);
    }

    private sealed class StubServiceProvider(Dictionary<Type, object> map) : IServiceProvider
    {
        public object? GetService(Type serviceType)
            => map.TryGetValue(serviceType, out var value) ? value : null;
    }

    // ---------------- BatchEdit（跨文件原子批量） ----------------

    /// <summary>两个文件各改一处：都写入，结果按文件分节。</summary>
    [TestMethod]
    public async Task BatchEditFilesAsync_TwoFiles_AppliesAll()
    {
        var a = Write("ba.txt", "alpha beta");
        var b = Write("bb.txt", "gamma delta");

        var result = await _group.BatchEditFilesAsync(new List<FileEditOperation>
        {
            new() { Path = a, OldString = "beta", NewString = "BETA" },
            new() { Path = b, OldString = "delta", NewString = "DELTA" }
        });

        Assert.IsTrue(result.IsSuccess, result.Message);
        Assert.AreEqual("alpha BETA", File.ReadAllText(a));
        Assert.AreEqual("gamma DELTA", File.ReadAllText(b));
        StringAssert.Contains(result.Data!, "[1/2]");
        StringAssert.Contains(result.Data!, "[2/2]");
    }

    /// <summary>任一条失败则整批不写：第二个文件不匹配时，第一个文件也必须保持原样。</summary>
    [TestMethod]
    public async Task BatchEditFilesAsync_OneFails_NothingWritten()
    {
        var a = Write("bc.txt", "keep me");
        var b = Write("bd.txt", "other");

        var result = await _group.BatchEditFilesAsync(new List<FileEditOperation>
        {
            new() { Path = a, OldString = "keep", NewString = "KEEP" },
            new() { Path = b, OldString = "not-exists", NewString = "X" }
        });

        Assert.IsFalse(result.IsSuccess);
        StringAssert.Contains(result.Message!, b);
        Assert.AreEqual("keep me", File.ReadAllText(a), "整批失败时不得发生部分写入");
        Assert.AreEqual("other", File.ReadAllText(b));
    }

    /// <summary>同一文件多条按出现顺序依次应用（等价 MultiEdit）。</summary>
    [TestMethod]
    public async Task BatchEditFilesAsync_SameFileMultipleEdits_AppliesInOrder()
    {
        var p = Write("be.txt", "one two three");

        var result = await _group.BatchEditFilesAsync(new List<FileEditOperation>
        {
            new() { Path = p, OldString = "one", NewString = "1" },
            new() { Path = p, OldString = "three", NewString = "3" }
        });

        Assert.IsTrue(result.IsSuccess, result.Message);
        Assert.AreEqual("1 two 3", File.ReadAllText(p));
        StringAssert.Contains(result.Data!, "（2 条）");
    }

    /// <summary>edits 为空：明确失败，不动磁盘。</summary>
    [TestMethod]
    public async Task BatchEditFilesAsync_EmptyEdits_ReturnsFail()
    {
        var result = await _group.BatchEditFilesAsync([]);
        Assert.IsFalse(result.IsSuccess);
        StringAssert.Contains(result.Message!, "不能为空");
    }

    /// <summary>
    /// 嵌套 path 的锚定：edits[].path 不经过绑定层，必须由工具按工作区根解析。
    /// </summary>
    [TestMethod]
    public async Task BatchEditFilesAsync_RelativePath_ResolvedAgainstWorkspaceRoot()
    {
        Write("bf.txt", "rel old");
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
        var group = new FileSystemToolGroup(new ToolConfirmationService(ctx, options), null, () => _root);

        var result = await group.BatchEditFilesAsync(new List<FileEditOperation>
        {
            new() { Path = "bf.txt", OldString = "rel old", NewString = "rel new" }
        });

        Assert.IsTrue(result.IsSuccess, result.Message);
        Assert.AreEqual("rel new", File.ReadAllText(Path.Combine(_root, "bf.txt")));
    }
}
