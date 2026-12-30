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
*文件名： MergedTypesRegressionTests
*版本号： net10.0
*唯一标识：6f0c02f6-9a0d-425c-bd2c-2acfa667d94b
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/12/31 14:00:00
*描述：SaeaContext/SaeaResultExtensions 合并到 LuBan.Web.Core.Utils 后的类型与日志回归用例
*
*=================================================
*修改标记
*修改时间：2026/12/31 14:00:00
*修改人： yswenli
*版本号： net10.0
*描述：新增，验证合并命名空间、DownloadFileUtil 静态转发与文件结果日志兼容
*
*****************************************************************************/
using System.Net;
using System.Text;

using LuBan.Web.Core.AspNetCore.Extentions;
using LuBan.Web.Core.Tests.Support;
using LuBan.Web.Core.Utils;

using SAEA.MVC.Results;

namespace LuBan.Web.Core.Tests;

/// <summary>
/// 合并类型与文件结果日志回归用例。
/// </summary>
[TestClass]
public class MergedTypesRegressionTests
{
    /// <summary>
    /// 合并后的类型位于 LuBan.Web.Core.Utils，扩展方法与静态转发入口保持延迟流式语义。
    /// </summary>
    [TestMethod]
    public void MergedTypes_NamespaceAndStaticFacade_KeepLazyDownloadSemantics()
    {
        Assert.AreEqual("LuBan.Web.Core.Utils", typeof(SaeaContext).Namespace, "SaeaContext 应位于 LuBan.Web.Core.Utils");
        Assert.AreEqual("LuBan.Web.Core.Utils", typeof(SaeaResultExtensions).Namespace, "SaeaResultExtensions 应位于 LuBan.Web.Core.Utils");

        var stream = new TrackingReadStream(Encoding.UTF8.GetBytes("facade-content"));
        var result = DownloadFileUtil.Download(stream, "facade.txt") as FileStreamResult;

        Assert.IsNotNull(result, "DownloadFileUtil.Download(Stream) 应返回 FileStreamResult");
        Assert.AreEqual("facade.txt", result!.FileName, "应保留下载文件名");
        Assert.IsNull(result.Content, "延迟流式结果不应填充 Content");
        Assert.AreEqual(14L, result.Length, "Length 应等于流长度");
        Assert.AreEqual(0L, stream.BytesRead, "构造结果不应读取正文");
        Assert.IsFalse(stream.IsDisposed, "构造结果不应关闭流");

        result.Dispose();

        Assert.IsTrue(stream.IsDisposed, "Dispose 应兜底关闭数据流");
        Assert.AreEqual(0L, stream.BytesRead, "Dispose 不应读取正文");

        var textResult = DownloadFileUtil.Download("hello", "hello.txt") as FileStreamResult;

        Assert.IsNotNull(textResult, "DownloadFileUtil.Download(string,string) 应返回 FileStreamResult");
        Assert.AreEqual(5L, textResult!.Length, "文本导出长度应为 UTF-8 字节数");
        textResult.Dispose();

        var csvResult = DownloadFileUtil.ExportCsvTextFile("A,B\n1,2", "data.csv") as FileStreamResult;

        Assert.IsNotNull(csvResult, "DownloadFileUtil.ExportCsvTextFile 应返回 FileStreamResult");
        Assert.IsTrue(csvResult!.Length is > 0, "CSV 导出应带长度");
        csvResult.Dispose();
    }

    /// <summary>
    /// 合并后日志文本仍正确记录 FileContentResult 的文件名与内容长度。
    /// </summary>
    [TestMethod]
    public void GetResultLogText_FileContentResult_StillLogsContentLength()
    {
        var result = new FileContentResult(new byte[5], "application/octet-stream", "content.bin");

        var log = ((SAEA.Http.Model.IHttpResult)result).GetHttpResultLogText("/files/fallback.bin");

        Assert.AreEqual("下载文件：content.bin，大小：5 bytes", log, "FileContentResult 仍应按 Content 长度记录日志");
    }

    /// <summary>
    /// DownloadFileUtil 与 SaeaResultExtensions 同命名空间后，下载扩展调用不产生歧义。
    /// </summary>
    [TestMethod]
    public void DownloadExtension_MergedNamespace_ResolvesWithoutAmbiguity()
    {
        var stream = new TrackingReadStream(new byte[] { 1, 2, 3, 4 });
        var result = stream.Download("ext.bin") as FileStreamResult;

        Assert.IsNotNull(result, "扩展方法应解析为 SaeaResultExtensions.Download");
        Assert.AreEqual(HttpStatusCode.OK, result!.Status, "状态码应为 200");
        Assert.AreEqual(4L, result.Length, "Length 应为 4");
        result.Dispose();
    }
}
