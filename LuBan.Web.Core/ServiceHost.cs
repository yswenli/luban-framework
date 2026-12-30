/****************************************************************************
  _           ____                ______                     __          __        _
 | |         |  _ \              |  ____|                    \ \        / /       | |
 | |    _   _| |_) | __ _ _ __   | |__ _ __ __ _ _ __ ___   __\ \  /\  / /__  _ __| | __
 | |   | | | |  _ < / _` | '_ \  |  __| '__/ _` | '_ ` _ \ / _ \ \/  \/ / _ \| '__| |/ /
 | |___| |_| | |_) | (_| | | | |_| |  | | | (_| | | | | | |  __/\  /\  / (_) | |  |   <
 |______\__,_|____/ \__,_|_| |_(_)_|  |_|  \__,_|_| |_| |_|\___| \/  \/ \___/|_|  |_|\_\
*Copyright (c) YSWenli All Rights Reserved.
*CLR版本： .net10.0
*机器名称：WALLE
*Author：yswenli
*命名空间：LuBan.Web.Core
*文件名： ServiceHost
*版本号： V1.0.0.0
*唯一标识：51df356d-d1e0-416d-a9e7-669c318d1902
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2025/7/2 16:33:38
*描述：服务容器
*
*=================================================
*修改标记
*修改时间：2026/12/31 10:00:00
*修改人： yswenli
*版本号： v2026.12.29.2
*描述：恢复 https:// 地址的 TLS 监听：解析证书并在 Start 前启用 UseSsl（固定 TLS 1.2），拒绝 http/https 混配
*
*****************************************************************************/
using LuBan.Web.Core.Utils;
using LuBan.Web.SaeaAdapter;

using Microsoft.Extensions.Options;

using System.Security.Authentication;

namespace LuBan.Web.Core;

/// <summary>
/// 服务容器
/// </summary>
internal static class ServiceHost
{
    static string _serviceName = string.Empty;

    /// <summary>
    /// 容器启动事件
    /// </summary>
    public static event Action? OnStarted = null;
    /// <summary>
    /// 容器关闭事件
    /// </summary>
    public static event Action? OnStopping = null;
    /// <summary>
    /// 容器关闭后事件
    /// </summary>
    public static event Action? OnStopped = null;

    /// <summary>
    /// WebApi辅助角色服务工具类
    /// </summary>
    static ServiceHost()
    {
        _serviceName = HostingOptions.ServiceName;
        ConsoleUtil.SetTitle(_serviceName);
        ConsoleUtil.PrintName();
        ConsoleUtil.IsEnabled = !HostingOptions.AppOptions.HideConsoleLog;
    }

    /// <summary>
    /// 配置
    /// </summary>
    public static HostingOptions HostingOptions
    {
        get
        {
            return HostingOptions.Default;
        }
    }

    /// <summary>
    /// 当前服务配置的名称
    /// </summary>
    public static string ServiceName
    {
        get
        {
            return _serviceName;
        }
    }

    /// <summary>
    /// 启动后打开的url
    /// </summary>
    public static string OpenUrl
    {
        get; set;
    }

    /// <summary>
    /// 是否是windows平台
    /// </summary>
    public static bool IsWinPlantform
    {
        get
        {
            return RuntimeUtil.IsWindows();
        }
    }

    static void Started(string[] args)
    {
        ConsoleUtil.WriteNewLine();
        if (HostingOptions.EnableVideoThumbnail == true && VideoUtil.FFmpegPath.IsNullOrEmpty())
        {
            var videoConfigErrorMsg = "视频缩略图功能未能启用，请配置启动参数 --ffmpeg {ffmpeg完整地址}";
            Logger.Error(videoConfigErrorMsg);
        }
        LoggerCollector.Instance.Start();
        ArgumentException.ThrowIfNullOrWhiteSpace(OpenUrl, "OpenUrl");
        ProcessUtil.Navigate($"{OpenUrl.TrimEnd('/')}{HostingOptions.AppOptions.StartPath}");
        Logger.Info($"{_serviceName} Api 服务已启动,接口文档地址: {OpenUrl.TrimEnd('/')}{HostingOptions.AppOptions.StartPath}{Environment.NewLine}", ConsoleColor.Green);
        OnStarted?.Invoke();
        if (HostingOptions.EnableBackgroundJob)
        {
            JobServiceLoader.Init(HostingOptions.BackgroundJobNames);
            JobServiceLoader.Start();
            Logger.Info($"{_serviceName} Jobs 服务已启动", ConsoleColor.Green);
        }
        if (ApprovalFlowOptions.Default.AutoApproval == true)
        {
            FlowEngine.Instance.Start();
            Logger.Info("ApprovalFlowEngine 已启动", ConsoleColor.Green);
        }
        ConsoleUtil.WriteLine($"Ctrl+C 安全退出服务{Environment.NewLine}{Environment.NewLine}", color: ConsoleColor.Yellow);
    }

    static void Stopping()
    {
        ConsoleUtil.WriteLine($"{_serviceName} 正在停止...", color: ConsoleColor.Yellow);

        LocalCacheUtil.Close();

        ConsoleUtil.WriteLine($"{_serviceName} 正在保存缓存文件...", color: ConsoleColor.Yellow);

        OnStopping?.Invoke();
    }

    static void Stoped()
    {
        if (ApprovalFlowOptions.Default.AutoApproval == true)
        {
            FlowEngine.Instance.Stop();
            Logger.Info("ApprovalFlowEngine 已停止", ConsoleColor.DarkYellow);
        }
        if (HostingOptions.EnableBackgroundJob)
        {
            JobServiceLoader.Stop();
            Logger.Info($"{_serviceName} Jobs 服务已停止", ConsoleColor.DarkYellow);
        }
        OnStopped?.Invoke();
        Logger.Info($"{_serviceName} Api 服务已停止", ConsoleColor.DarkYellow);
        LoggerCollector.Instance.Stop();
        ConsoleUtil.Close();
    }

    /// <summary>
    /// 创建 WebApp
    /// </summary>
    /// <param name="args"></param>
    /// <returns></returns>
    public static SAEAMvcApplication CreateWebApplication(string[] args)
    {
        WebApp.EnsureMvcJsonConfigured();

        //参数示例 --environment env
        EnvironmentUtil.SetEnvironment(args);
        //参数示例 --ffmpeg c:/bin/ffmpeg.exe
        VideoUtil.SetFFmpegPath(args);

        var hostingOptions = HostingOptions.Default;
        var appOptions = hostingOptions.AppOptions ?? throw new InvalidOperationException("配置文件中缺少HostingOptions:AppOptions配置");
        var contentRoot = Directory.GetCurrentDirectory();
        var environmentName = EnvironmentUtil.GetEnvironment();
        if (string.IsNullOrWhiteSpace(environmentName))
            environmentName = hostingOptions.Environment ?? string.Empty;

        var maxRequestBodySize = appOptions.MaxRequestSize <= 0
            ? 20 * 1024 * 1024
            : (int)Math.Min(appOptions.MaxRequestSize, int.MaxValue);

        var config = new SAEAMvcApplicationConfig
        {
            ContentRoot = contentRoot,
            Root = "wwwroot",
            EnvironmentName = environmentName,
            MaxRequestBodySize = maxRequestBodySize
        };

        var app = new SAEAMvcApplication(config);

        if (args != null && args.Length > 0)
            app.UseCommandLineArgs(args);

        var useHttps = SetWebAppUrls(app, args);

        if (useHttps)
        {
            var certificate = HttpsCertificateResolver.Resolve(app.Configuration, app.ContentRootPath);
            app.UseSsl(options =>
            {
                options.ServerCertificate = certificate;
                // SAEA TLS 1.3 对 RSA 证书仍用 PKCS#1 签名方案，现代客户端会以 illegal_parameter/wrong signature type 拒绝握手；
                // 在 SAEA 修复前固定 TLS 1.2，保证浏览器与 curl 可正常完成握手。
                options.Protocols = SslProtocols.Tls12;
            });
        }

        app.ConfigureServices(services =>
        {
            services.ConfigureServices(app.Configuration, app.ContentRootPath);
            // Swashbuckle 服务注册期读取 IWebHostEnvironment，用 SAEA HostEnvironment 适配
            Swagger.SwaggerConfigureService.AddSwaggerHostEnvironment(services, app.Environment);
        });

        app.Configure(app.Environment, null);

        return app;
    }

    /// <summary>
    /// 设置 webapp 的 urls
    /// </summary>
    /// <param name="app"></param>
    /// <param name="args"></param>
    /// <returns>监听地址包含 https:// 时返回 true</returns>
    static bool SetWebAppUrls(SAEAMvcApplication app, string[]? args)
    {
        List<string> serviceUrls = [];
        if (args != null && args.Length > 0)
        {
            var urls = ArgsUtil.Read<string>(args, "urls");
            if (urls.IsNotNullOrEmpty())
            {
                serviceUrls.AddRange([.. urls.Split([";", ","], StringSplitOptions.RemoveEmptyEntries)]);
            }
        }
        if (serviceUrls.Count < 1) serviceUrls.AddRange([.. HostingOptions.AppOptions.Urls]);
        if (serviceUrls.Count < 1) throw new Exception("请配置启动参数 --urls {urls} 或 appsettings.json 中的 HostingOptions.AppOptions.Urls");

        var enabledUrls = new List<string>();
        foreach (var item in serviceUrls)
        {
            if (item.IsNullOrEmpty()) continue;
            OpenUrl = item;
            enabledUrls.Add(item);
        }
        if (enabledUrls.Count < 1) throw new Exception("请配置启动参数 --urls {urls} 或 appsettings.json 中的 HostingOptions.AppOptions.Urls");

        HttpsCertificateResolver.EnsureConsistentSchemes(enabledUrls);
        app.UseUrls(enabledUrls.ToArray());
        return HttpsCertificateResolver.ContainsHttps(enabledUrls);
    }

    /// <summary>
    /// 启动宿主、注入日志并启动手动托管的 IHostedService
    /// </summary>
    /// <param name="app">SAEA MVC 应用</param>
    /// <param name="args">启动参数</param>
    /// <returns>已启动的托管服务清单</returns>
    static List<IHostedService> StartHost(SAEAMvcApplication app, string[] args)
    {
        app.Start();

        var provider = app.ServiceProvider;
        new DiContainer(new RequestAwareServiceProvider(provider)).UseAsGlobal();

        var loggerFactory = provider.GetRequiredService<ILoggerFactory>();
        Logger.SetLogger(loggerFactory);
        Logger.SetSerializer(LuBan.Logging.LuBanLoggingServiceExtensions.CreateLuBanSerializer());
        var loggingOptions = provider.GetService<IOptions<LuBan.Logging.Configuration.LuBanLoggingOptions>>()?.Value;
        if (loggingOptions != null)
            Logger.EnableConsoleOutput = loggingOptions.EnableConsole;

        var hostedServices = new List<IHostedService>();
        try
        {
            foreach (var hostedService in provider.GetServices<IHostedService>())
            {
                hostedService.StartAsync(CancellationToken.None).GetAwaiter().GetResult();
                hostedServices.Add(hostedService);
            }
        }
        catch
        {
            StopHostedServices(hostedServices);
            try { app.Stop(); } catch { }
            throw;
        }

        Started(args);
        return hostedServices;
    }

    /// <summary>
    /// 逆序停止托管服务
    /// </summary>
    /// <param name="hostedServices">已启动的托管服务清单</param>
    static void StopHostedServices(List<IHostedService> hostedServices)
    {
        for (var i = hostedServices.Count - 1; i >= 0; i--)
        {
            try
            {
                hostedServices[i].StopAsync(CancellationToken.None).GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                Logger.Warn("停止托管服务失败", ex);
            }
        }
        hostedServices.Clear();
    }

    /// <summary>
    /// 创建 SAEA.Mvc 服务宿主并阻塞运行
    /// </summary>
    /// <param name="args"></param>
    /// <param name="onStartuped"></param>
    public static void RunWebHost(string[] args, Action? onStartuped = null)
    {
        _ = onStartuped;
        var app = CreateWebApplication(args);
        var hostedServices = StartHost(app, args);
        using var wait = new ManualResetEventSlim(false);
        ConsoleCancelEventHandler cancelHandler = (s, e) =>
        {
            e.Cancel = true;
            wait.Set();
        };
        Console.CancelKeyPress += cancelHandler;
        try
        {
            wait.Wait();
        }
        finally
        {
            Console.CancelKeyPress -= cancelHandler;
            Stopping();
            StopHostedServices(hostedServices);
            try { app.Stop(); } catch (Exception ex) { Logger.Warn("停止SAEA.Mvc宿主失败", ex); }
            Stoped();
        }
    }

    /// <summary>
    /// 创建 SAEA.Mvc 服务宿主并异步运行
    /// </summary>
    /// <param name="args"></param>
    /// <param name="onStartuped"></param>
    /// <returns></returns>
    public static async Task RunWebHostAsync(string[] args, Action? onStartuped = null)
    {
        _ = onStartuped;
        var app = CreateWebApplication(args);
        var hostedServices = StartHost(app, args);
        var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        ConsoleCancelEventHandler cancelHandler = (s, e) =>
        {
            e.Cancel = true;
            tcs.TrySetResult(true);
        };
        Console.CancelKeyPress += cancelHandler;
        try
        {
            await tcs.Task.ConfigureAwait(false);
        }
        finally
        {
            Console.CancelKeyPress -= cancelHandler;
            Stopping();
            StopHostedServices(hostedServices);
            try { app.Stop(); } catch (Exception ex) { Logger.Warn("停止SAEA.Mvc宿主失败", ex); }
            Stoped();
        }
    }

    /// <summary>
    /// 获取请求上下文
    /// </summary>
    public static SAEA.MVC.Hosting.HttpContext? HttpContext
    {
        get
        {
            return SaeaContext.Current;
        }
    }
}
