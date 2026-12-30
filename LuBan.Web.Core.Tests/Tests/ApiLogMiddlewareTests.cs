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
*文件名： ApiLogMiddlewareTests
*版本号： net10.0
*唯一标识：7f3a0d9e-9f25-4d6a-9a64-2a7f0f0c9d41
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/12/31 15:00:00
*描述：ApiLogMiddleware 记录下载 Range/HEAD 真实最终状态的回归用例
*
*=================================================
*修改标记
*修改时间：2026/12/31 15:00:00
*修改人： yswenli
*版本号： net10.0
*描述：新增，通过 Logger.OnCalled 断言 Range 206/416 与 HEAD/普通 GET 的日志状态码和文件摘要
*
*****************************************************************************/
using System.Net;
using System.Net.Http;

using LuBan.Common.LogCom;
using LuBan.Web.Core.Attributes;
using LuBan.Web.Core.Tests.Controllers;
using LuBan.Web.Core.Tests.Support;

namespace LuBan.Web.Core.Tests;

/// <summary>
/// ApiLogMiddleware 记录下载 Range/HEAD 真实最终状态的回归用例。
/// </summary>
[TestClass]
[DoNotParallelize]
public class ApiLogMiddlewareTests
{
    private static readonly TimeSpan LogTimeout = TimeSpan.FromSeconds(10);

    /// <summary>
    /// DownloadAsync(Stream) 的普通 GET、Range 206、不可满足 Range 416 与 HEAD 均记录真实最终状态和文件摘要。
    /// </summary>
    /// <returns>该用例的异步执行任务。</returns>
    [TestMethod]
    public async Task ApiLogMiddleware_DownloadStream_LogsActualFinalStatusForGetRangeHead()
    {
        await WithLoggingCoreAppAsync(async (port, client, _) =>
        {
            var expectedLength = DownloadProbeController.PayloadLength;
            var expectedOutput = $"下载文件：report.bin，大小：{expectedLength} bytes";

            await AssertRequestLogAsync(client, port, "/coreprobe/download/stream", HttpMethod.Get, null,
                HttpStatusCode.OK, expectedOutput).ConfigureAwait(false);

            await AssertRequestLogAsync(client, port, "/coreprobe/download/stream", HttpMethod.Get, "bytes=0-9",
                HttpStatusCode.PartialContent, expectedOutput).ConfigureAwait(false);

            await AssertRequestLogAsync(client, port, "/coreprobe/download/stream", HttpMethod.Get, "bytes=" + expectedLength + "-",
                HttpStatusCode.RequestedRangeNotSatisfiable, expectedOutput).ConfigureAwait(false);

            await AssertRequestLogAsync(client, port, "/coreprobe/download/stream", HttpMethod.Head, null,
                HttpStatusCode.OK, expectedOutput).ConfigureAwait(false);
        }).ConfigureAwait(false);
    }

    /// <summary>
    /// PhysicalFile 的普通 GET、Range 206、不可满足 Range 416 与 HEAD 均记录真实最终状态和文件摘要。
    /// </summary>
    /// <returns>该用例的异步执行任务。</returns>
    [TestMethod]
    public async Task ApiLogMiddleware_PhysicalFile_LogsActualFinalStatusForGetRangeHead()
    {
        await WithLoggingCoreAppAsync(async (port, client, rootDirectory) =>
        {
            var payload = new byte[128 * 1024];

            for (var i = 0; i < payload.Length; i++)
                payload[i] = (byte)((i * 3) % 251);

            var filePath = Path.Combine(rootDirectory, "physical-log.bin");

            File.WriteAllBytes(filePath, payload);
            DownloadProbeController.PhysicalFilePath = filePath;
            DownloadProbeController.PhysicalDownloadName = "physical-log.bin";

            try
            {
                var expectedOutput = $"下载文件：physical-log.bin，大小：{payload.Length} bytes";

                await AssertRequestLogAsync(client, port, "/coreprobe/physical", HttpMethod.Get, null,
                    HttpStatusCode.OK, expectedOutput).ConfigureAwait(false);

                await AssertRequestLogAsync(client, port, "/coreprobe/physical", HttpMethod.Get, "bytes=0-15",
                    HttpStatusCode.PartialContent, expectedOutput).ConfigureAwait(false);

                await AssertRequestLogAsync(client, port, "/coreprobe/physical", HttpMethod.Get, "bytes=" + payload.Length + "-",
                    HttpStatusCode.RequestedRangeNotSatisfiable, expectedOutput).ConfigureAwait(false);

                await AssertRequestLogAsync(client, port, "/coreprobe/physical", HttpMethod.Head, null,
                    HttpStatusCode.OK, expectedOutput).ConfigureAwait(false);
            }
            finally
            {
                DownloadProbeController.PhysicalFilePath = null;
                DownloadProbeController.PhysicalDownloadName = null;
            }
        }).ConfigureAwait(false);
    }

    private static async Task AssertRequestLogAsync(
        HttpClient client,
        int port,
        string path,
        HttpMethod method,
        string? range,
        HttpStatusCode expectedStatus,
        string expectedOutput)
    {
        var captured = new TaskCompletionSource<ApiLogInfo>(TaskCreationOptions.RunContinuationsAsynchronously);
        var urlPart = path;

        void Handler(ApiLogInfo info)
        {
            if (info.Url != null && info.Url.IndexOf(urlPart, StringComparison.Ordinal) >= 0)
                captured.TrySetResult(info);
        }

        // Logger.OnCalled 是 ApiLogMiddleware 调用 Logger.ApiCallLog 后触发的确定性事件出口，
        // 用例串行执行并仅在本次请求期间订阅，避免触碰全局日志文件与配置。
        Logger.OnCalled += Handler;

        try
        {
            HttpStatusCode status;

            using (var response = await TestAppFactory.SendWithReadyRetryAsync(client, () =>
            {
                var request = new HttpRequestMessage(method, TestAppFactory.BaseUrl(port, path));

                if (range != null) request.Headers.TryAddWithoutValidation("Range", range);

                return request;
            }).ConfigureAwait(false))
            {
                status = response.StatusCode;
                await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
            }

            Assert.AreEqual(expectedStatus, status, $"{method} {path} 响应状态码不符");

            var log = await captured.Task.WaitAsync(LogTimeout).ConfigureAwait(false);

            Assert.AreEqual(method.Method, log.RequestMethod, $"{method} {path} 日志方法应一致");
            Assert.AreEqual((int)expectedStatus, log.StatusCode, $"{method} {path} 日志 statusCode 应记录真实最终状态");
            Assert.AreEqual(expectedOutput, log.Output, $"{method} {path} 日志应保持文件名与长度摘要");
        }
        finally
        {
            Logger.OnCalled -= Handler;
        }
    }

    private static async Task WithLoggingCoreAppAsync(Func<int, HttpClient, string, Task> action)
    {
        var port = TestAppFactory.GetFreePort();
        var rootName = TestAppFactory.CreateRootName();
        var rootDirectory = TestAppFactory.GetRootDirectory(rootName);
        var app = TestAppFactory.CreateApp(rootName, port);

        try
        {
            app.UseApiLog();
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
}
