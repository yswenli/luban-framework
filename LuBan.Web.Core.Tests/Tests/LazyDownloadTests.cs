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
*文件名： LazyDownloadTests
*版本号： net10.0
*唯一标识：56e37f58-2bde-4ade-9537-aa76af04c61c
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/12/31 14:00:00
*描述：下载与物理文件延迟流式、Range、HEAD、流释放与无静态缓存回归用例
*
*=================================================
*修改标记
*修改时间：2026/12/31 14:00:00
*修改人： yswenli
*版本号： net10.0
*描述：新增，覆盖 BaseController 下载与物理文件的真实 HTTP 延迟流式行为
*
*****************************************************************************/
using System.Net;
using System.Net.Http;

using LuBan.Web.Core.AspNetCore.Extentions;
using LuBan.Web.Core.Tests.Controllers;
using LuBan.Web.Core.Tests.Support;

using SAEA.MVC.Results;

namespace LuBan.Web.Core.Tests;

/// <summary>
/// 下载与物理文件延迟流式、Range、HEAD、流释放与无静态缓存回归用例。
/// </summary>
[TestClass]
[DoNotParallelize]
public class LazyDownloadTests
{
    /// <summary>
    /// DownloadAsync(Stream) 构造结果时不读取不释放流，HTTP 写出后释放流且不走静态缓存。
    /// </summary>
    /// <returns>该用例的异步执行任务。</returns>
    [TestMethod]
    public async Task DownloadAsync_Stream_HttpStreamsBodyAndDisposesStream()
    {
        await WithCoreAppAsync(async (port, client, _) =>
        {
            using var response = await TestAppFactory.GetAsync(client, BaseUrl(port, "/coreprobe/download/stream")).ConfigureAwait(false);

            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, "流下载应返回 200");
            Assert.AreEqual("application/octet-stream", response.Content.Headers.ContentType?.MediaType, "应输出声明的 Content-Type");
            Assert.AreEqual((long)DownloadProbeController.PayloadLength, response.Content.Headers.ContentLength, "Content-Length 应等于流长度");

            var disposition = Header(response, "Content-Disposition");
            StringAssert.Contains(disposition, "attachment;", "应输出附件下载头");
            StringAssert.Contains(disposition, "filename=\"report.bin\"", "应输出下载文件名");

            var body = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
            var expected = DownloadProbeController.BuildPayload();

            CollectionAssert.AreEqual(expected, body, "下载正文应与源流逐字节一致");

            var result = DownloadProbeController.LastResult;
            var stream = DownloadProbeController.LastStream;

            Assert.IsNotNull(result, "探针应记录返回的文件结果");
            Assert.IsNotNull(stream, "探针应记录数据流");
            Assert.IsNull(result!.Content, "延迟流式结果不应填充 Content");
            Assert.AreEqual((long)expected.Length, result.Length, "结果 Length 应等于源流长度");
            Assert.AreEqual(0L, DownloadProbeController.ReadBytesAtReturn, "返回结果时不应预读数据流");
            Assert.IsTrue(stream!.IsDisposed, "响应完成后应释放数据流");
            Assert.AreEqual((long)expected.Length, stream.BytesRead, "流式发送应读完整个数据流");
            Assert.IsFalse(response.Headers.Contains("Cache-Control"), "流文件结果不应进入普通响应缓存");
        }).ConfigureAwait(false);
    }

    /// <summary>
    /// DownloadAsync(Stream) 的 Range 命中返回 206，不可满足返回 416，两次都释放数据流。
    /// </summary>
    /// <returns>该用例的异步执行任务。</returns>
    [TestMethod]
    public async Task DownloadAsync_Stream_Range_Returns206And416AndDisposesStream()
    {
        await WithCoreAppAsync(async (port, client, _) =>
        {
            var expected = DownloadProbeController.BuildPayload();

            using (var response = await TestAppFactory.SendWithReadyRetryAsync(client, () =>
            {
                var request = new HttpRequestMessage(HttpMethod.Get, BaseUrl(port, "/coreprobe/download/stream"));
                request.Headers.TryAddWithoutValidation("Range", "bytes=0-9");
                return request;
            }).ConfigureAwait(false))
            {
                Assert.AreEqual(HttpStatusCode.PartialContent, response.StatusCode, "Range 命中应返回 206");
                Assert.AreEqual("bytes 0-9/" + expected.Length, Header(response, "Content-Range"), "应写完整 Content-Range");
                Assert.AreEqual("bytes", Header(response, "Accept-Ranges"), "应声明支持字节区间");

                var body = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);

                Assert.AreEqual(10, body.Length, "206 正文应为区间长度");
                CollectionAssert.AreEqual(expected.Take(10).ToArray(), body, "206 正文应为源流前 10 字节");
                Assert.IsTrue(DownloadProbeController.LastStream!.IsDisposed, "206 响应后应释放数据流");
            }

            using (var response = await TestAppFactory.SendWithReadyRetryAsync(client, () =>
            {
                var request = new HttpRequestMessage(HttpMethod.Get, BaseUrl(port, "/coreprobe/download/stream"));
                request.Headers.TryAddWithoutValidation("Range", "bytes=" + expected.Length + "-");
                return request;
            }).ConfigureAwait(false))
            {
                Assert.AreEqual(HttpStatusCode.RequestedRangeNotSatisfiable, response.StatusCode, "不可满足区间应返回 416");
                Assert.AreEqual("bytes */" + expected.Length, Header(response, "Content-Range"), "416 应写完整长度");
                Assert.AreEqual(0L, response.Content.Headers.ContentLength, "416 正文长度应为 0");

                var body = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);

                Assert.AreEqual(0, body.Length, "416 不应带正文");
                Assert.IsTrue(DownloadProbeController.LastStream!.IsDisposed, "416 响应后应释放数据流");
            }
        }).ConfigureAwait(false);
    }

    /// <summary>
    /// DownloadAsync(Stream) 的 HEAD 只返回报头不读正文，响应后释放数据流。
    /// </summary>
    /// <returns>该用例的异步执行任务。</returns>
    [TestMethod]
    public async Task DownloadAsync_Stream_Head_ReturnsHeadersWithoutBodyAndDisposesStream()
    {
        await WithCoreAppAsync(async (port, client, _) =>
        {
            using var response = await TestAppFactory.SendWithReadyRetryAsync(client, () =>
                new HttpRequestMessage(HttpMethod.Head, BaseUrl(port, "/coreprobe/download/stream"))).ConfigureAwait(false);

            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, "HEAD 流文件应返回 200");
            Assert.AreEqual((long)DownloadProbeController.PayloadLength, response.Content.Headers.ContentLength, "HEAD 应返回完整 Content-Length");

            var body = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);

            Assert.AreEqual(0, body.Length, "HEAD 不应携带正文");
            Assert.IsTrue(DownloadProbeController.LastStream!.IsDisposed, "HEAD 完成后应释放数据流");
            Assert.AreEqual(0L, DownloadProbeController.LastStream.BytesRead, "HEAD 不应读取正文");
        }).ConfigureAwait(false);
    }

    /// <summary>
    /// PhysicalFile 路径首次返回 200 与附件头，文件修改后再次请求返回新内容，证明不进入静态缓存；Range/HEAD/404 语义保持。
    /// </summary>
    /// <returns>该用例的异步执行任务。</returns>
    [TestMethod]
    public async Task PhysicalFile_Http_StreamsWithoutStaticCacheAndKeepsRangeHeadAndNotFound()
    {
        await WithCoreAppAsync(async (port, client, rootDirectory) =>
        {
            var filePath = Path.Combine(rootDirectory, "physical.bin");
            var first = CreatePayload(128 * 1024, 1);
            var second = CreatePayload(200 * 1024, 7);

            File.WriteAllBytes(filePath, first);
            DownloadProbeController.PhysicalFilePath = filePath;
            DownloadProbeController.PhysicalDownloadName = "physical.bin";

            try
            {
                using (var response = await TestAppFactory.GetAsync(client, BaseUrl(port, "/coreprobe/physical")).ConfigureAwait(false))
                {
                    Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, "PhysicalFile 应返回 200");
                    Assert.AreEqual((long)first.Length, response.Content.Headers.ContentLength, "首次 Content-Length 应为文件长度");
                    StringAssert.Contains(Header(response, "Content-Disposition"), "filename=\"physical.bin\"", "应输出下载文件名");

                    var body = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);

                    CollectionAssert.AreEqual(first, body, "首次正文应与文件一致");
                }

                // 响应完成后文件流必须已释放，否则 Windows 上这里写入会因共享冲突失败
                File.WriteAllBytes(filePath, second);

                using (var response = await TestAppFactory.GetAsync(client, BaseUrl(port, "/coreprobe/physical")).ConfigureAwait(false))
                {
                    Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, "修改文件后再次请求应返回 200");
                    Assert.AreEqual((long)second.Length, response.Content.Headers.ContentLength, "修改文件后 Content-Length 应反映新长度，不能命中静态缓存");

                    var body = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);

                    CollectionAssert.AreEqual(second, body, "修改文件后正文应为新内容，不能命中静态缓存");
                }

                using (var response = await TestAppFactory.SendWithReadyRetryAsync(client, () =>
                {
                    var request = new HttpRequestMessage(HttpMethod.Get, BaseUrl(port, "/coreprobe/physical"));
                    request.Headers.TryAddWithoutValidation("Range", "bytes=0-15");
                    return request;
                }).ConfigureAwait(false))
                {
                    Assert.AreEqual(HttpStatusCode.PartialContent, response.StatusCode, "PhysicalFile Range 应返回 206");
                    Assert.AreEqual("bytes 0-15/" + second.Length, Header(response, "Content-Range"), "PhysicalFile 应返回正确区间");

                    var body = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);

                    CollectionAssert.AreEqual(second.Take(16).ToArray(), body, "PhysicalFile 206 正文应为区间切片");
                }

                using (var response = await TestAppFactory.SendWithReadyRetryAsync(client, () =>
                    new HttpRequestMessage(HttpMethod.Head, BaseUrl(port, "/coreprobe/physical"))).ConfigureAwait(false))
                {
                    Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, "PhysicalFile HEAD 应返回 200");
                    Assert.AreEqual((long)second.Length, response.Content.Headers.ContentLength, "PhysicalFile HEAD 应返回完整 Content-Length");

                    var body = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);

                    Assert.AreEqual(0, body.Length, "PhysicalFile HEAD 不应携带正文");
                }

                DownloadProbeController.PhysicalFilePath = Path.Combine(rootDirectory, "missing.bin");

                using (var response = await TestAppFactory.GetAsync(client, BaseUrl(port, "/coreprobe/physical")).ConfigureAwait(false))
                {
                    Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode, "PhysicalFile 文件不存在应返回 404");
                }
            }
            finally
            {
                DownloadProbeController.PhysicalFilePath = null;
                DownloadProbeController.PhysicalDownloadName = null;
            }
        }).ConfigureAwait(false);
    }

    /// <summary>
    /// DownloadAsync(物理路径) 返回流式内容与附件文件名，文件缺失返回 404；字节数组重载仍可下载。
    /// </summary>
    /// <returns>该用例的异步执行任务。</returns>
    [TestMethod]
    public async Task DownloadAsync_PathAndBytes_HttpStreamsAndMissingReturns404()
    {
        await WithCoreAppAsync(async (port, client, rootDirectory) =>
        {
            var filePath = Path.Combine(rootDirectory, "path-download.bin");
            var payload = CreatePayload(4096, 3);

            File.WriteAllBytes(filePath, payload);
            DownloadProbeController.PathDownloadFile = filePath;

            try
            {
                using (var response = await TestAppFactory.GetAsync(client, BaseUrl(port, "/coreprobe/download/path")).ConfigureAwait(false))
                {
                    Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, "路径下载应返回 200");
                    Assert.AreEqual((long)payload.Length, response.Content.Headers.ContentLength, "路径下载 Content-Length 应正确");
                    StringAssert.Contains(Header(response, "Content-Disposition"), "filename=\"path-download.bin\"", "应使用物理文件名作为下载名");

                    var body = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);

                    CollectionAssert.AreEqual(payload, body, "路径下载正文应与文件一致");
                }

                DownloadProbeController.PathDownloadFile = Path.Combine(rootDirectory, "missing-download.bin");

                using (var response = await TestAppFactory.GetAsync(client, BaseUrl(port, "/coreprobe/download/path")).ConfigureAwait(false))
                {
                    Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode, "路径下载文件不存在应返回 404");
                }

                var bytePayload = DownloadProbeController.BuildPayload(2048);

                using (var response = await TestAppFactory.GetAsync(client, BaseUrl(port, "/coreprobe/download/bytes")).ConfigureAwait(false))
                {
                    Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, "字节数组下载应返回 200");
                    Assert.AreEqual((long)bytePayload.Length, response.Content.Headers.ContentLength, "字节数组下载 Content-Length 应正确");
                    StringAssert.Contains(Header(response, "Content-Disposition"), "filename=\"bytes.bin\"", "应输出字节数组下载文件名");

                    var body = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);

                    CollectionAssert.AreEqual(bytePayload, body, "字节数组下载正文应一致");
                }
            }
            finally
            {
                DownloadProbeController.PathDownloadFile = null;
            }
        }).ConfigureAwait(false);
    }

    /// <summary>
    /// 日志文本对延迟 FileStreamResult 记录文件名与 Length，不读取正文；无法获取长度时标记流式未知。
    /// </summary>
    [TestMethod]
    public void GetResultLogText_FileStreamResult_LogsFileNameAndLength()
    {
        var payload = new byte[123];
        var stream = new TrackingReadStream(payload);
        using var result = new FileStreamResult(stream, "application/octet-stream", "report.bin");

        var log = ((SAEA.Http.Model.IHttpResult)result).GetHttpResultLogText("/files/original.bin");

        Assert.AreEqual("下载文件：report.bin，大小：123 bytes", log, "可定位流应记录文件名与字节长度");
        Assert.AreEqual(0L, stream.BytesRead, "生成日志不应读取正文");
        Assert.IsFalse(stream.IsDisposed, "生成日志不应释放数据流");

        var nonSeekStream = new TrackingReadStream(new byte[10], canSeek: false);
        using var nonSeekResult = new FileStreamResult(nonSeekStream, "application/octet-stream", "stream.bin");

        var nonSeekLog = ((SAEA.Http.Model.IHttpResult)nonSeekResult).GetHttpResultLogText("/files/stream.bin");

        Assert.AreEqual("下载文件：stream.bin（流式，大小未知）", nonSeekLog, "不可定位流应记录流式未知长度");
    }

    private static async Task WithCoreAppAsync(Func<int, HttpClient, string, Task> action)
    {
        var port = TestAppFactory.GetFreePort();
        var rootName = TestAppFactory.CreateRootName();
        var rootDirectory = TestAppFactory.GetRootDirectory(rootName);
        var app = TestAppFactory.CreateApp(rootName, port);

        try
        {
            app.Start();
            TestAppFactory.PrepareCoreHosting(app);

            using var client = TestAppFactory.CreateHttpClient();

            await action(port, client, rootDirectory).ConfigureAwait(false);
        }
        finally
        {
            TestAppFactory.StopQuietly(app);
            TestAppFactory.DeleteRootDirectory(rootName);
        }
    }

    private static byte[] CreatePayload(int length, int seed)
    {
        var payload = new byte[length];

        for (var i = 0; i < payload.Length; i++)
            payload[i] = (byte)((i * seed) % 251);

        return payload;
    }

    private static string BaseUrl(int port, string path)
    {
        return TestAppFactory.BaseUrl(port, path);
    }

    private static string Header(HttpResponseMessage response, string name)
    {
        if (response.Headers.TryGetValues(name, out var values))
            return string.Join(",", values);

        if (response.Content.Headers.TryGetValues(name, out values))
            return string.Join(",", values);

        return string.Empty;
    }
}
