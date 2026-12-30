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
*命名空间：LuBan.Web.Core.Tests.Support
*文件名： TestAppFactory
*版本号： V1.0.0.0
*唯一标识：0eb2c60d-6e8a-4660-896f-512ca19f6b23
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/12/30 12:00:00
*描述：适配层端到端用例的 SAEA.Mvc 宿主工厂与就绪重试。
*
*=================================================
*修改标记
*修改时间：2026/12/31 14:00:00
*修改人： yswenli
*版本号： net10.0
*描述：迁移到 LuBan.Web.Core.Tests，补充 BaseController 探针宿主所需的最小配置与全局容器桥接。
*
*****************************************************************************/
using System.Net;
using System.Net.Http;
using System.Net.Sockets;

using LuBan.Common;
using LuBan.DI;
using LuBan.Web.Core;

using Microsoft.Extensions.Configuration;

using SAEA.MVC.Hosting;

namespace LuBan.Web.Core.Tests.Support;

/// <summary>
/// 适配层端到端用例的宿主工厂：随机回环端口、临时站点根目录与带就绪重试的请求发送。
/// </summary>
public static class TestAppFactory
{
    /// <summary>
    /// 用例统一使用的回环地址。
    /// </summary>
    public const string LoopbackHost = "127.0.0.1";

    private const int ReadyIntervalMilliseconds = 100;

    private static readonly TimeSpan ReadyTimeout = TimeSpan.FromSeconds(10);

    private static readonly object HostingSync = new();

    private static bool _hostingConfigInitialized;

    /// <summary>
    /// 取一个当前空闲的回环端口，先占后放，避免用例之间撞端口。
    /// </summary>
    /// <returns>可监听的端口号</returns>
    public static int GetFreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);

        listener.Start();

        try
        {
            return ((IPEndPoint)listener.LocalEndpoint).Port;
        }
        finally
        {
            listener.Stop();
        }
    }

    /// <summary>
    /// 生成一个只含安全字符的临时站点根目录名。
    /// </summary>
    /// <returns>根目录名，相对当前运行根目录</returns>
    public static string CreateRootName()
    {
        return "luban-web-core-tests-" + Guid.NewGuid().ToString("N");
    }

    /// <summary>
    /// 取临时站点根目录的物理路径，不存在时创建。
    /// </summary>
    /// <param name="rootName">根目录名</param>
    /// <returns>根目录完整路径</returns>
    public static string GetRootDirectory(string rootName)
    {
        var directory = Path.Combine(Directory.GetCurrentDirectory(), rootName);

        if (!Directory.Exists(directory)) Directory.CreateDirectory(directory);

        return directory;
    }

    /// <summary>
    /// 删除临时站点根目录，删不掉不影响用例结论。
    /// </summary>
    /// <param name="rootName">根目录名</param>
    public static void DeleteRootDirectory(string rootName)
    {
        try
        {
            var directory = Path.Combine(Directory.GetCurrentDirectory(), rootName);

            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    /// <summary>
    /// 创建 MVC 应用实例，站点根目录指向临时目录。
    /// </summary>
    /// <param name="rootName">根目录名</param>
    /// <param name="port">监听端口</param>
    /// <returns>尚未启动的应用实例</returns>
    public static SAEAMvcApplication CreateApp(string rootName, int port)
    {
        return new SAEAMvcApplication(rootName, port);
    }

    /// <summary>
    /// 为 LuBan BaseController 探针准备最小 HostingOptions 配置并把全局容器桥接到当前应用，
    /// 确保控制器基类构造时能解析宿主环境。
    /// </summary>
    /// <param name="app">已启动的应用实例</param>
    public static void PrepareCoreHosting(SAEAMvcApplication app)
    {
        if (app == null) throw new ArgumentNullException(nameof(app));
        if (app.ServiceProvider == null) throw new InvalidOperationException("应用尚未启动");

        lock (HostingSync)
        {
            if (!_hostingConfigInitialized)
            {
                var configuration = new ConfigurationBuilder()
                    .AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["HostingOptions:ServiceName"] = "LuBan.Web.Core.Tests",
                        ["HostingOptions:Domain"] = "http://" + LoopbackHost,
                        ["HostingOptions:Environment"] = "Test",
                        ["HostingOptions:AppOptions:Urls:0"] = "http://" + LoopbackHost + ":0",
                        ["HostingOptions:AppOptions:StartPath"] = "/swagger",
                        ["HostingOptions:AppOptions:MaxRequestSize"] = "1048576",
                        ["HostingOptions:AppOptions:StaticPaths:0"] = "wwwroot"
                    })
                    .Build();

                configuration.InitConfigUtil();
                _hostingConfigInitialized = true;
            }

            new DiContainer(app.ServiceProvider).UseAsGlobal();
        }
    }

    /// <summary>
    /// 停止应用并吞掉异常：收尾阶段服务可能已停止或端口已释放，失败不应覆盖用例结论。
    /// </summary>
    /// <param name="app">待停止的应用实例，可为 null</param>
    public static void StopQuietly(SAEAMvcApplication? app)
    {
        if (app == null) return;

        try
        {
            app.Stop();
        }
        catch (Exception)
        {
        }
    }

    /// <summary>
    /// 创建请求客户端，超时固定为 20 秒，并禁用自动 Cookie 容器便于用例手工控制 Cookie。
    /// </summary>
    /// <returns>请求客户端</returns>
    public static HttpClient CreateHttpClient()
    {
        var handler = new HttpClientHandler
        {
            UseCookies = false
        };

        return new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(20)
        };
    }

    /// <summary>
    /// 发 GET 请求，连接尚未就绪时在 10 秒内重试。
    /// </summary>
    /// <param name="client">请求客户端</param>
    /// <param name="url">完整地址</param>
    /// <returns>响应</returns>
    public static Task<HttpResponseMessage> GetAsync(HttpClient client, string url)
    {
        return SendWithReadyRetryAsync(client, () => new HttpRequestMessage(HttpMethod.Get, url));
    }

    /// <summary>
    /// 发送请求：首次连接被拒绝时按 100 毫秒间隔重试，最长 10 秒。
    /// </summary>
    /// <param name="client">请求客户端</param>
    /// <param name="requestFactory">请求工厂，每次尝试新建请求</param>
    /// <returns>响应</returns>
    public static async Task<HttpResponseMessage> SendWithReadyRetryAsync(HttpClient client, Func<HttpRequestMessage> requestFactory)
    {
        var deadline = DateTime.UtcNow + ReadyTimeout;

        while (true)
        {
            try
            {
                return await client.SendAsync(requestFactory()).ConfigureAwait(false);
            }
            catch (HttpRequestException) when (DateTime.UtcNow < deadline)
            {
                await Task.Delay(ReadyIntervalMilliseconds).ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// 拼接用例地址。
    /// </summary>
    /// <param name="port">监听端口</param>
    /// <param name="path">相对路径</param>
    /// <returns>完整 URL</returns>
    public static string BaseUrl(int port, string path)
    {
        return "http://" + LoopbackHost + ":" + port + path;
    }
}
