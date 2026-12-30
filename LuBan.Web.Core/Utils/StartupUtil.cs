/****************************************************************************
  _           ____                ______                     __          __        _
 | |         |  _ \              |  ____|                    \ \        / /       | |
 | |    _   _| |_) | __ _ _ __   | |__ _ __ __ _ _ __ ___   __\ \  /\  / /__  _ __| | __
 | |   | | | |  _ < / _` | '_ \  |  __| '__/ _` | '_ ` _ \ / _ \ \/  \/ / _ \| '__| |/ /
 | |___| |_| | |_) | (_| | | | |_| |  | | | (_| | | | | | |  __/\  /\  / (_) | |  |   <
 |______\__,_|____/ \__,_|_| |_(_)_|  |_|  \__,_|_| |_| |_|\___| \/  \/ \___/|_|  |_|\_\
*Copyright @ yswenli All Rights Reserved.
*CLR版本： .net10.0
*机器名称：YSWENLI
*公司名称：yswenli
*命名空间：LuBan.Web.Core.Utils
*文件名： StartupUtil
*版本号： V1.0.0.0
*唯一标识：ba773eaf-9688-41bc-b9a6-1139cd402004
*当前的用户域：yswenli
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2022/7/14 13:45:37
*描述：asp.net core 初始化
*
*=====================================================================
*修改标记
*修改时间：2026/12/30 18:50:00
*修改人： yswenli
*版本号： v2026.12.29.2
*描述：验证码注册显式传入配置，兼容 SAEA 宿主以实例方式注册 IConfiguration
*
*****************************************************************************/

namespace LuBan.Web.Core.Utils;

/// <summary>
/// SAEA.Mvc 初始化
/// </summary>
public static class StartupUtil
{
    /// <summary>
    /// 致命初始化异常输出后、进程退出前的驻留时长（毫秒），便于使用者看清控制台上的异常信息。
    /// </summary>
    private const int FatalErrorDisplayDelayMs = 5000;

    static HostingOptions _hostingConfig;

    /// <summary>
    /// SAEA.Mvc 初始化
    /// </summary>
    static StartupUtil()
    {
        _hostingConfig = HostingOptions.Default;
    }

    /// <summary>
    /// 初始化
    /// </summary>
    /// <param name="services"></param>
    /// <param name="configuration"></param>
    /// <param name="contentRootPath">站点内容根，用于解析 Agent 的相对工作目录；为空时回退到程序目录</param>
    public static void ConfigureServices(this IServiceCollection services, IConfiguration configuration, string? contentRootPath = null)
    {
        try
        {
            //设置全局服务提供容器，暂由 SAEA 宿主统一构建 provider
            DiContainer.Instance.ResetServices(services);

            //设置全局读写配置工具
            configuration.InitConfigUtil();

            //注册LuBan文件日志服务
            services.AddLuBanFileLogger();

            //设置全局文化信息
            services.SetCurrentCulture();

            //添加配置中心
            services.AddNacosConfigCenterService(configuration, _hostingConfig);

            //全局自动注入di，带InjectionAttribute的IScoped，ISingleton，ITransient
            services.AutoInjectAllCustomerServices();

            //全局自动注入事件总线
            services.AddEventBus(options =>
            {
                options.MaxQueueCapacity = 10000;
                options.EnablePersistence = true;
            });
            //全局自动注入事件处理器
            services.AddEventHandlers();

            //添加mapper对象映射
            services.AddObjectMapper();

            //配置controllers兼容入口
            services.SetControllers(_hostingConfig);

            //添加swagger.json文件生成
            services.AddSwaggerDocGen(_hostingConfig);

            //配置请求大小限制
            services.ConfigServerHost(_hostingConfig);

            //图形验证码：显式传入配置，Lazy.Captcha.Core 无参重载会按实现工厂解析 IConfiguration，
            //SAEA 宿主以实例方式注册 IConfiguration 时该工厂为空会抛空引用
            ConsoleUtil.WriteLineWithCount("正在初始化图形验证码", color: ConsoleColor.Green);
            services.AddCaptcha(configuration);

            //配置db
            services.InitDataBaseOrm();

            //配置短信
            services.InitSms();

            //配置 Agent（db_config 优先，回退宿主配置；不完整则不启用）
            services.AddAIAgent(configuration, contentRootPath);

            //配置缓存
            services.AddServiceCache();

            //动态报表处理业务
            services.AddLuBanReporting();
        }
        catch (Exception ex)
        {
            ConsoleUtil.WriteLine($"An exception occurred during the api initialization of LuBanFramework: {ex}", color: ConsoleColor.Red);
            Thread.Sleep(FatalErrorDisplayDelayMs);
            Environment.Exit(-1);
        }
    }

    /// <summary>
    /// 注册中间件与全局过滤器
    /// </summary>
    /// <param name="app"></param>
    /// <param name="env"></param>
    /// <param name="onStartuped"></param>
    public static void Configure(this SAEAMvcApplication app,
        HostEnvironment env,
        Action<SAEAMvcApplication, HostEnvironment>? onStartuped = null)
    {
        // JWT 密钥校验失败应让启动失败，而不是吞掉异常进入无认证状态
        app.ConfigureJwtBearer(_hostingConfig);

        try
        {
            //是否启用大文件的分段获取
            app.SetEnablePartialRequest(_hostingConfig);

            //自定义swagger ui界面
            app.UseCustomerSwaggerUI(_hostingConfig);

            //异常捕获
            app.UseErrorHandler();

            //接口日志
            app.UseApiLog();

            //使用默认策略跨域
            app.UseDefaultCors();

            //在配置中指定静态文件目录
            app.SetStaticFileConfig(env, _hostingConfig);

            //启用在线用户校验（全局 Resource 过滤器）
            app.UseOnlineUserMiddleware();

            //数据范围权限（全局 Resource 过滤器）
            app.UseDataScopePermission();

            //启用默认谓词约定
            app.UseDefaultMethodConvention();

            //全局统一返回值
            app.Filters.Add<ApiResultConvertionAttribute>();
            //全局日志
            app.Filters.Add<ApiLogAttribute>();
            //接口请求参数检查
            app.Filters.Add<InputArgsValidateActionFilterAttribute>();

            //启用服务信息响应头
            app.SetServerInfo();

            //快捷自定义处理
            onStartuped?.Invoke(app, env);
        }
        catch (Exception ex)
        {
            Logger.Error($"LuBanFramework api configure error", ex);
        }
    }
}
