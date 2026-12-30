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
*公司名称：yswenli
*命名空间：LuBan.Web.Core.Tests
*文件名： SaeaResultTests
*版本号： net10.0
*唯一标识：ed177131-a85d-499e-9ba2-cc7c6f3beb25
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/12/30 12:00:00
*描述：SAEA.Mvc 下载与导出结果扩展方法的单元测试。
*
*=================================================
*修改标记
*修改时间：2026/12/31 14:00:00
*修改人： yswenli
*版本号： net10.0
*描述：迁移到 LuBan.Web.Core.Tests 并适配延迟流式 FileStreamResult 语义
*
*****************************************************************************/
using System.Data;
using System.Net;
using System.Text;

using LuBan.Common.IO;
using LuBan.Web.Core.Utils;
using SAEA.MVC.Hosting;
using SAEA.MVC.Results;

namespace LuBan.Web.Core.Tests;

/// <summary>
/// SAEA.Mvc 下载与导出结果扩展方法的单元测试。
/// </summary>
[TestClass]
public class SaeaResultTests
{
    /// <summary>
    /// 测试导出模型。
    /// </summary>
    public sealed class SampleExportModel
    {
        /// <summary>
        /// 名称
        /// </summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>
        /// 年龄
        /// </summary>
        public int Age { get; set; }
    }

    /// <summary>
    /// 流下载返回延迟流式文件结果，构造不读取不关闭流，Dispose 兜底关闭传入流。
    /// </summary>
    [TestMethod]
    public void Download_Stream_ReturnsFileStreamResult()
    {
        var bytes = Encoding.UTF8.GetBytes("file-content");
        var stream = new MemoryStream(bytes);

        var result = stream.Download("a.txt");

        var fileResult = result as FileStreamResult;

        Assert.IsNotNull(fileResult, "流下载应返回 FileStreamResult");
        Assert.AreEqual(HttpStatusCode.OK, fileResult!.Status, "状态码应为 200");
        Assert.AreEqual(FileTypeUtil.GetHttpContentType("a.txt"), fileResult.ContentType, "Content-Type 应取文件扩展名对应类型");
        Assert.AreEqual("a.txt", fileResult.FileName, "应写入下载文件名");
        Assert.IsNull(fileResult.Content, "延迟流式结果不应填充 Content");
        Assert.AreEqual((long)bytes.Length, fileResult.Length, "Length 应等于流长度");
        Assert.IsTrue(stream.CanRead, "结果构造后不应关闭传入流");

        fileResult.Dispose();

        Assert.IsFalse(stream.CanRead, "未写出时 Dispose 应关闭传入流");
    }

    /// <summary>
    /// 流下载传入 null 返回空结果。
    /// </summary>
    [TestMethod]
    public void Download_NullStream_ReturnsEmptyResult()
    {
        var result = SaeaResultExtensions.Download((Stream?)null, "a.txt");

        Assert.IsInstanceOfType(result, typeof(EmptyResult), "空流应返回 EmptyResult");
    }

    /// <summary>
    /// 物理文件下载返回不带下载文件名的延迟文件流结果，文件不存在返回空结果。
    /// </summary>
    [TestMethod]
    public void Download_FilePath_ReturnsInlineFileResultOrEmpty()
    {
        var directory = CreateTempDirectory();

        try
        {
            var filePath = Path.Combine(directory, "inline.txt");
            var bytes = Encoding.UTF8.GetBytes("inline-content");

            File.WriteAllBytes(filePath, bytes);

            var result = filePath.Download();
            var fileResult = result as FileStreamResult;

            Assert.IsNotNull(fileResult, "物理文件下载应返回 FileStreamResult");
            Assert.AreEqual(FileTypeUtil.GetHttpContentType(filePath), fileResult!.ContentType, "Content-Type 应取文件扩展名对应类型");
            Assert.IsNull(fileResult.FileName, "物理文件下载保持旧行为不写下载文件名");
            Assert.IsNull(fileResult.Content, "延迟流式结果不应填充 Content");
            Assert.AreEqual((long)bytes.Length, fileResult.Length, "Length 应等于文件长度");
            fileResult.Dispose();

            var missing = Path.Combine(directory, "missing.txt").Download();

            Assert.IsInstanceOfType(missing, typeof(EmptyResult), "文件不存在应返回 EmptyResult");
        }
        finally
        {
            DeleteTempDirectory(directory);
        }
    }

    /// <summary>
    /// 文本下载返回带文件名与 UTF-8 长度的延迟文件流结果，空文本返回空结果。
    /// </summary>
    [TestMethod]
    public void Download_Text_ReturnsFileStreamResultOrEmpty()
    {
        var result = "hello-text".Download("t.txt");
        var fileResult = result as FileStreamResult;

        Assert.IsNotNull(fileResult, "文本下载应返回 FileStreamResult");
        Assert.AreEqual("t.txt", fileResult!.FileName, "应写入下载文件名");
        Assert.IsNull(fileResult.Content, "延迟流式结果不应填充 Content");
        Assert.AreEqual((long)Encoding.UTF8.GetByteCount("hello-text"), fileResult.Length, "Length 应等于 UTF-8 字节数");
        fileResult.Dispose();

        var empty = SaeaResultExtensions.Download((string?)null, "t.txt");

        Assert.IsInstanceOfType(empty, typeof(EmptyResult), "空文本应返回 EmptyResult");
    }

    /// <summary>
    /// CSV 文本导出返回延迟文件流结果，空文本返回空结果。
    /// </summary>
    [TestMethod]
    public void ExportCsvTextFile_ReturnsFileStreamResultOrEmpty()
    {
        var csv = "Name,Age\nsaea,42";
        var result = csv.ExportCsvTextFile("data.csv");
        var fileResult = result as FileStreamResult;

        Assert.IsNotNull(fileResult, "CSV 文本导出应返回 FileStreamResult");
        Assert.AreEqual("data.csv", fileResult!.FileName, "应写入下载文件名");
        Assert.IsNull(fileResult.Content, "延迟流式结果不应填充 Content");
        Assert.AreEqual((long)Encoding.UTF8.GetByteCount(csv), fileResult.Length, "Length 应等于 CSV UTF-8 字节数");
        fileResult.Dispose();

        var empty = string.Empty.ExportCsvTextFile("data.csv");

        Assert.IsInstanceOfType(empty, typeof(EmptyResult), "空 CSV 文本应返回 EmptyResult");
    }

    /// <summary>
    /// MapPath 优先使用 Web 根目录，缺失时回退内容根目录。
    /// </summary>
    [TestMethod]
    public void MapPath_UsesWebRoot_ThenFallsBackToContentRoot()
    {
        var directory = CreateTempDirectory();

        try
        {
            var webRoot = Path.Combine(directory, "wwwroot");
            var env = new HostEnvironment(directory, webRoot);

            Assert.AreEqual(Path.Combine(env.WebRootPath, "files", "a.txt"), env.MapPath(Path.Combine("files", "a.txt")), "有 Web 根目录时应基于 WebRootPath 拼接");

            env.WebRootPath = null!;

            Assert.AreEqual(Path.Combine(env.ContentRootPath, "files", "a.txt"), env.MapPath(Path.Combine("files", "a.txt")), "WebRootPath 为空时应回退 ContentRootPath");
        }
        finally
        {
            DeleteTempDirectory(directory);
        }
    }

    /// <summary>
    /// DataTable 导出空数据返回空结果，CSV 与 Excel 导出返回非空延迟文件结果。
    /// </summary>
    [TestMethod]
    public void ExportFile_DataTable_ExportsCsvExcelAndEmpty()
    {
        var directory = CreateTempDirectory();

        try
        {
            var env = new HostEnvironment(directory);
            var emptyTable = new DataTable();
            emptyTable.Columns.Add("Name");
            emptyTable.Columns.Add("Age");

            var empty = env.ExportFile(emptyTable, "empty.csv");

            Assert.IsInstanceOfType(empty, typeof(EmptyResult), "空 DataTable 应返回 EmptyResult");

            var table = new DataTable();
            table.Columns.Add("Name");
            table.Columns.Add("Age");
            table.Rows.Add("saea", 42);

            var csv = env.ExportFile(table, "data.csv") as FileStreamResult;

            Assert.IsNotNull(csv, "CSV 导出应返回 FileStreamResult");
            Assert.AreEqual("data.csv", csv!.FileName, "CSV 文件名应正确");
            Assert.IsNull(csv.Content, "延迟流式结果不应填充 Content");
            Assert.IsTrue(csv.Length is > 0, "CSV 正文长度不应为空");
            csv.Dispose();

            var excel = env.ExportFile(table, "data.xls") as FileStreamResult;

            Assert.IsNotNull(excel, "Excel 导出应返回 FileStreamResult");
            Assert.AreEqual("data.xls", excel!.FileName, "Excel 文件名应正确");
            Assert.IsNull(excel.Content, "延迟流式结果不应填充 Content");
            Assert.IsTrue(excel.Length is > 0, "Excel 正文长度不应为空");
            excel.Dispose();
        }
        finally
        {
            DeleteTempDirectory(directory);
        }
    }

    /// <summary>
    /// 模型集合导出空数据返回空结果，CSV 与 Excel 导出返回非空延迟文件结果。
    /// </summary>
    [TestMethod]
    public void ExportFile_Models_ExportsCsvExcelAndEmpty()
    {
        var directory = CreateTempDirectory();

        try
        {
            var env = new HostEnvironment(directory);
            var empty = env.ExportFile(Array.Empty<SampleExportModel>(), "empty.csv");

            Assert.IsInstanceOfType(empty, typeof(EmptyResult), "空模型集合应返回 EmptyResult");

            var models = new[]
            {
                new SampleExportModel { Name = "saea", Age = 42 }
            };

            var csv = env.ExportFile(models, "models.csv") as FileStreamResult;

            Assert.IsNotNull(csv, "CSV 模型导出应返回 FileStreamResult");
            Assert.AreEqual("models.csv", csv!.FileName, "CSV 文件名应正确");
            Assert.IsNull(csv.Content, "延迟流式结果不应填充 Content");
            Assert.IsTrue(csv.Length is > 0, "CSV 正文长度不应为空");
            csv.Dispose();

            var excel = env.ExportFile(models, "models.xls") as FileStreamResult;

            Assert.IsNotNull(excel, "Excel 模型导出应返回 FileStreamResult");
            Assert.AreEqual("models.xls", excel!.FileName, "Excel 文件名应正确");
            Assert.IsNull(excel.Content, "延迟流式结果不应填充 Content");
            Assert.IsTrue(excel.Length is > 0, "Excel 正文长度不应为空");
            excel.Dispose();
        }
        finally
        {
            DeleteTempDirectory(directory);
        }
    }

    /// <summary>
    /// 环境下载从 Download 目录取值，拒绝目录穿越并在缺失时返回空结果。
    /// </summary>
    [TestMethod]
    public void Download_Environment_ReadsDownloadDirectoryAndRejectsTraversal()
    {
        var directory = CreateTempDirectory();

        try
        {
            var env = new HostEnvironment(directory);
            var downloadDirectory = Path.Combine(directory, "Download");
            Directory.CreateDirectory(downloadDirectory);

            var content = Encoding.UTF8.GetBytes("download-content");
            File.WriteAllBytes(Path.Combine(downloadDirectory, "sample.txt"), content);
            File.WriteAllBytes(Path.Combine(directory, "secret.txt"), content);

            var result = env.Download("sample.txt") as FileStreamResult;

            Assert.IsNotNull(result, "Download 目录中的文件应返回 FileStreamResult");
            Assert.IsNull(result!.Content, "延迟流式结果不应填充 Content");
            Assert.AreEqual((long)content.Length, result.Length, "Length 应与文件一致");
            Assert.AreEqual(FileTypeUtil.GetHttpContentType("sample.txt"), result.ContentType, "Content-Type 应取扩展名对应类型");
            result.Dispose();

            var traversal = env.Download("../secret.txt");

            Assert.IsInstanceOfType(traversal, typeof(BadRequestObjectResult), "目录穿越路径应返回 400");
            Assert.AreEqual(System.Net.HttpStatusCode.BadRequest, traversal.Status, "目录穿越状态码应为 400");

            var missing = env.Download("missing.txt");

            Assert.IsInstanceOfType(missing, typeof(EmptyResult), "不存在的文件应返回 EmptyResult");
        }
        finally
        {
            DeleteTempDirectory(directory);
        }
    }

    /// <summary>
    /// 创建临时目录。
    /// </summary>
    /// <returns>临时目录完整路径</returns>
    private static string CreateTempDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), "luban-core-result-" + Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(directory);

        return directory;
    }

    /// <summary>
    /// 删除临时目录，删不掉不影响用例结论。
    /// </summary>
    /// <param name="directory">临时目录完整路径</param>
    private static void DeleteTempDirectory(string directory)
    {
        try
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
