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
*命名空间：LuBan.Web.SaeaAdapter.Tests
*文件名： SaeaContextTests
*版本号： V1.0.0.0
*唯一标识：892fb985-d411-4b79-883a-76ef4a83e3f0
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/12/30 12:00:00
*描述：SAEA.Mvc 上下文适配助手的端到端用例。
*
*=================================================
*修改标记
*修改时间：2026/12/30 12:00:00
*修改人： yswenli
*版本号： V1.0.0.0
*描述：新增，覆盖报头回退、客户端 IP、请求体、响应体、Cookie 与 HasStarted。
*
*****************************************************************************/
using System.Net;
using System.Net.Http;
using System.Text;

using LuBan.Web.SaeaAdapter.Tests.Controllers;
using LuBan.Web.SaeaAdapter.Tests.Tests.Support;

namespace LuBan.Web.SaeaAdapter.Tests;

/// <summary>
/// SAEA.Mvc 上下文适配助手的端到端用例。
/// </summary>
[TestClass]
public class SaeaContextTests
{
    /// <summary>
    /// 请求外读取 SaeaContext.Current 返回 null。
    /// </summary>
    [TestMethod]
    public void SaeaContext_OutsideRequest_ReturnsNull()
    {
        SAEA.MVC.Hosting.HttpContext? current = null;

        var thread = new Thread(() => current = SaeaContext.Current);

        thread.Start();
        thread.Join();

        Assert.IsNull(current, "请求外 Current 应为 null");
    }

    /// <summary>
    /// 报头查找不区分大小写，含冒号的值从原始报头回退读取。
    /// </summary>
    /// <returns>该用例的异步执行任务。</returns>
    [TestMethod]
    public async Task Context_HeaderLookup_IsCaseInsensitiveAndSupportsColonValues()
    {
        await WithAppAsync(async (port, client) =>
        {
            var url = TestAppFactory.BaseUrl(port, "/saeaadapter/context");

            using var response = await TestAppFactory.SendWithReadyRetryAsync(client, () =>
            {
                var request = new HttpRequestMessage(HttpMethod.Get, url);

                request.Headers.TryAddWithoutValidation("X-Test", "test-header");
                request.Headers.TryAddWithoutValidation("X-Colon", "alpha:beta:gamma");
                request.Headers.TryAddWithoutValidation("Origin", "https://example.com");
                request.Headers.TryAddWithoutValidation("X-Forwarded-For", "1.2.3.4:5678, 5.6.7.8");

                return request;
            }).ConfigureAwait(false);

            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, "上下文探针应返回 200");

            var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            var parts = body.Split('|');

            Assert.AreEqual(7, parts.Length, "探针应输出 7 个字段");
            Assert.AreEqual("test-header", parts[0], "大小写不同的报头名应命中");
            Assert.AreEqual("alpha:beta:gamma", parts[1], "含冒号报头应回退原始文本得到完整值");
            Assert.AreEqual("https://example.com", parts[2], "Origin 含冒号值应完整读取");
            Assert.AreEqual("1.2.3.4:5678, 5.6.7.8", parts[3], "GetHeaderValues 应返回完整 X-Forwarded-For");
            Assert.AreEqual("1.2.3.4:5678", parts[4], "GetClientIp 应取 X-Forwarded-For 首值");
            Assert.AreEqual("<null>", parts[5], "缺失报头应返回 null");
            Assert.AreEqual("0", parts[6], "缺失报头值集合应为空");
        }).ConfigureAwait(false);
    }

    /// <summary>
    /// 无 X-Forwarded-For 时客户端 IP 回退到远端地址。
    /// </summary>
    /// <returns>该用例的异步执行任务。</returns>
    [TestMethod]
    public async Task Context_ClientIp_WithoutForwardedHeader_UsesRemoteAddress()
    {
        await WithAppAsync(async (port, client) =>
        {
            var url = TestAppFactory.BaseUrl(port, "/saeaadapter/context");

            using var response = await TestAppFactory.GetAsync(client, url).ConfigureAwait(false);

            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, "上下文探针应返回 200");

            var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            var parts = body.Split('|');

            Assert.AreEqual(TestAppFactory.LoopbackHost, parts[4], "无转发头时应回退本机远端地址");
        }).ConfigureAwait(false);
    }

    /// <summary>
    /// 请求体连续读取两次内容一致，且读取后流位置复位到 0。
    /// </summary>
    /// <returns>该用例的异步执行任务。</returns>
    [TestMethod]
    public async Task Context_RequestBody_ReadTwicePreservesContentAndPosition()
    {
        await WithAppAsync(async (port, client) =>
        {
            var url = TestAppFactory.BaseUrl(port, "/saeaadapter/body");

            using var response = await TestAppFactory.SendWithReadyRetryAsync(client, () =>
                new HttpRequestMessage(HttpMethod.Post, url)
                {
                    Content = new StringContent("hello-saea-body", Encoding.UTF8, "text/plain")
                }).ConfigureAwait(false);

            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, "请求体探针应返回 200");

            var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

            Assert.AreEqual("hello-saea-body|hello-saea-body|0|0|hello-saea-body|0|hello-saea-body", body, "请求体多次读取内容应一致且位置保持 0");
        }).ConfigureAwait(false);
    }

    /// <summary>
    /// 请求体文本按最大字符数截断，UTF-8 多字节字符按字符计数。
    /// </summary>
    /// <returns>该用例的异步执行任务。</returns>
    [TestMethod]
    public async Task Context_RequestBodyText_TruncatesToMaxLength()
    {
        await WithAppAsync(async (port, client) =>
        {
            var url = TestAppFactory.BaseUrl(port, "/saeaadapter/bodytruncated");

            using var response = await TestAppFactory.SendWithReadyRetryAsync(client, () =>
                new HttpRequestMessage(HttpMethod.Post, url)
                {
                    Content = new StringContent("你好世界abc", Encoding.UTF8, "text/plain")
                }).ConfigureAwait(false);

            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, "截断探针应返回 200");

            var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

            Assert.AreEqual("你好世界|0", body, "应按字符数截断并复位流位置");
        }).ConfigureAwait(false);
    }

    /// <summary>
    /// WriteResponseAsync 直接写出响应正文，HTTP 客户端能收到并刷新。
    /// </summary>
    /// <returns>该用例的异步执行任务。</returns>
    [TestMethod]
    public async Task Context_WriteResponseAsync_WritesBodyToClient()
    {
        await WithAppAsync(async (port, client) =>
        {
            var url = TestAppFactory.BaseUrl(port, "/saeaadapter/response/write");

            using var response = await TestAppFactory.GetAsync(client, url).ConfigureAwait(false);

            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, "直接写响应体应返回 200");
            Assert.IsTrue(response.Content.Headers.ContentType?.ToString().Contains("text/plain") == true, "Content-Type 应为 text/plain");

            var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

            Assert.AreEqual("saea-response-ok", body, "客户端应收到 WriteResponseAsync 写入的正文");
        }).ConfigureAwait(false);
    }

    /// <summary>
    /// 动作开始阶段 HasStarted 为 false。
    /// </summary>
    /// <returns>该用例的异步执行任务。</returns>
    [TestMethod]
    public async Task Context_HasStarted_IsFalseAtActionStart()
    {
        await WithAppAsync(async (port, client) =>
        {
            var url = TestAppFactory.BaseUrl(port, "/saeaadapter/response/started");

            using var response = await TestAppFactory.GetAsync(client, url).ConfigureAwait(false);

            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, "HasStarted 探针应返回 200");

            var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

            Assert.AreEqual("false", body, "动作开始时 HasStarted 应为 false");
        }).ConfigureAwait(false);
    }

    /// <summary>
    /// SetResponseBody 设置自定义包装流后，普通结果正文经包装写出并可被记录。
    /// </summary>
    /// <returns>该用例的异步执行任务。</returns>
    [TestMethod]
    public async Task Context_SetResponseBody_WrapsResultBody()
    {
        await WithAppAsync(async (port, client) =>
        {
            SaeaAdapterProbeController.LastRecording = null;

            var url = TestAppFactory.BaseUrl(port, "/saeaadapter/response/setbody");

            using var response = await TestAppFactory.GetAsync(client, url).ConfigureAwait(false);

            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, "自定义响应体探针应返回 200");

            var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

            Assert.AreEqual("wrapped-response", body, "客户端应收到普通结果正文");
            Assert.IsNotNull(SaeaAdapterProbeController.LastRecording, "动作应设置自定义包装流");
            Assert.AreEqual("wrapped-response", SaeaAdapterProbeController.LastRecording!.Captured, "包装流应记录结果正文");
        }).ConfigureAwait(false);
    }

    /// <summary>
    /// SetResponseBody 传入 null 抛出 ArgumentNullException。
    /// </summary>
    /// <returns>该用例的异步执行任务。</returns>
    [TestMethod]
    public async Task Context_SetResponseBody_NullBody_ThrowsArgumentNullException()
    {
        await WithAppAsync(async (port, client) =>
        {
            var url = TestAppFactory.BaseUrl(port, "/saeaadapter/response/setbodynull");

            using var response = await TestAppFactory.GetAsync(client, url).ConfigureAwait(false);

            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, "空响应体探针应返回 200");

            var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

            Assert.AreEqual("argument-null", body, "SetResponseBody(null) 应抛出 ArgumentNullException");
        }).ConfigureAwait(false);
    }

    /// <summary>
    /// Cookie 写入、读取与删除端到端往返正确。
    /// </summary>
    /// <returns>该用例的异步执行任务。</returns>
    [TestMethod]
    public async Task Context_Cookie_AppendReadDelete_RoundTrips()
    {
        await WithAppAsync(async (port, client) =>
        {
            using (var response = await TestAppFactory.GetAsync(client, TestAppFactory.BaseUrl(port, "/saeaadapter/cookie/set")).ConfigureAwait(false))
            {
                Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, "写入 Cookie 应返回 200");

                var setCookie = FindSetCookie(response, "luban_cookie=");

                Assert.IsNotNull(setCookie, "响应应包含 luban_cookie 的 Set-Cookie");
                StringAssert.Contains(setCookie, "luban_cookie=cookie-value", "Set-Cookie 应包含名称与值");
                StringAssert.Contains(setCookie, "Path=/", "Set-Cookie 应包含路径");
                StringAssert.Contains(setCookie, "HttpOnly", "Set-Cookie 应包含 HttpOnly");
                StringAssert.Contains(setCookie, "SameSite=Lax", "Set-Cookie 应包含 SameSite");
            }

            using (var response = await TestAppFactory.SendWithReadyRetryAsync(client, () =>
            {
                var request = new HttpRequestMessage(HttpMethod.Get, TestAppFactory.BaseUrl(port, "/saeaadapter/cookie/get"));

                request.Headers.TryAddWithoutValidation("Cookie", "luban_cookie=cookie-value");

                return request;
            }).ConfigureAwait(false))
            {
                Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, "读取 Cookie 应返回 200");

                var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

                Assert.AreEqual("cookie-value", body, "GetCookie 应读取请求携带的 Cookie 值");
            }

            using (var response = await TestAppFactory.GetAsync(client, TestAppFactory.BaseUrl(port, "/saeaadapter/cookie/get")).ConfigureAwait(false))
            {
                var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

                Assert.AreEqual("<null>", body, "未携带 Cookie 时 GetCookie 应返回 null");
            }

            using (var response = await TestAppFactory.GetAsync(client, TestAppFactory.BaseUrl(port, "/saeaadapter/cookie/delete")).ConfigureAwait(false))
            {
                Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, "删除 Cookie 应返回 200");

                var setCookie = FindSetCookie(response, "luban_cookie=");

                Assert.IsNotNull(setCookie, "删除响应应包含 luban_cookie 的 Set-Cookie");
                Assert.IsTrue(setCookie.StartsWith("luban_cookie=;", StringComparison.Ordinal), "删除 Cookie 应写出空值");
                StringAssert.Contains(setCookie, "Expires=Thu, 01 Jan 1970 00:00:00 GMT", "删除 Cookie 应写出过期时间");
                StringAssert.Contains(setCookie, "Path=/", "删除 Cookie 应包含路径");
            }
        }).ConfigureAwait(false);
    }

    /// <summary>
    /// 同一响应追加多个 Cookie 时客户端能收到多个 Set-Cookie 头。
    /// </summary>
    /// <returns>该用例的异步执行任务。</returns>
    [TestMethod]
    public async Task Context_AppendCookie_MultipleCookies_WritesMultipleSetCookieHeaders()
    {
        await WithAppAsync(async (port, client) =>
        {
            using var response = await TestAppFactory.GetAsync(client, TestAppFactory.BaseUrl(port, "/saeaadapter/cookie/setmulti")).ConfigureAwait(false);

            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, "多 Cookie 探针应返回 200");

            var first = FindSetCookie(response, "luban_a=");
            var second = FindSetCookie(response, "luban_b=");

            Assert.IsNotNull(first, "响应应包含 luban_a 的 Set-Cookie");
            Assert.IsNotNull(second, "响应应包含 luban_b 的 Set-Cookie");
            StringAssert.Contains(first, "luban_a=1", "第一个 Cookie 值应正确");
            StringAssert.Contains(second, "luban_b=2", "第二个 Cookie 值应正确");
            StringAssert.Contains(second, "Path=/saeaadapter", "第二个 Cookie 路径应正确");
        }).ConfigureAwait(false);
    }

    /// <summary>
    /// 从响应头中查找名称以指定前缀开头的 Set-Cookie 值。
    /// </summary>
    /// <param name="response">HTTP 响应</param>
    /// <param name="prefix">Set-Cookie 值前缀</param>
    /// <returns>匹配的 Set-Cookie 值；不存在时为 null</returns>
    private static string? FindSetCookie(HttpResponseMessage response, string prefix)
    {
        if (!response.Headers.TryGetValues("Set-Cookie", out var values)) return null;

        foreach (var value in values)
        {
            if (value.StartsWith(prefix, StringComparison.Ordinal)) return value;
        }

        return null;
    }

    /// <summary>
    /// 启动临时 SAEA.Mvc 宿主执行用例并在结束后停止与清理。
    /// </summary>
    /// <param name="action">接收端口与 HTTP 客户端的用例体</param>
    /// <returns>用例执行任务</returns>
    private static async Task WithAppAsync(Func<int, HttpClient, Task> action)
    {
        var port = TestAppFactory.GetFreePort();
        var rootName = TestAppFactory.CreateRootName();

        TestAppFactory.GetRootDirectory(rootName);

        var app = TestAppFactory.CreateApp(rootName, port);

        try
        {
            app.Start();

            using var client = TestAppFactory.CreateHttpClient();

            await action(port, client).ConfigureAwait(false);
        }
        finally
        {
            TestAppFactory.StopQuietly(app);
            TestAppFactory.DeleteRootDirectory(rootName);
        }
    }
}
