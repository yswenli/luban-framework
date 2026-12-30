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
*Author：yswenli
*命名空间：LuBan.Web.Core.AspNetCore
*文件名： ApiConfiguration
*版本号： V1.0.0.0
*唯一标识：17948d22-5c33-4ce6-9eb4-87bddc7d4bb4
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2024/8/7 13:41:12
*描述：接口页面相关服务项配置
*
*=================================================
*修改标记
*修改时间：2026/12/30 18:30:00
*修改人： yswenli
*版本号： v2026.12.29.2
*描述：迁移到 SAEA.Mvc 宿主、过滤器、结果与认证适配
*
*****************************************************************************/
namespace LuBan.Web.Core.AspNetCore;

/// <summary>
/// 接口页面相关服务项配置
/// </summary>
public static class ApiConfiguration
{
    /// <summary>
    /// 兼容保留的服务注册入口；MVC 过滤器与谓词约定由 SAEA.Mvc 宿主统一配置
    /// </summary>
    /// <param name="services"></param>
    /// <param name="hostingOptions"></param>
    public static void SetControllers(this IServiceCollection services, HostingOptions hostingOptions)
    {
        _ = services;
        _ = hostingOptions;
        ConsoleUtil.WriteLineWithCount("正在配置基于SAEA.Mvc框架的参数", color: ConsoleColor.Green);
    }

    /// <summary>
    /// 配置跨域策略
    /// </summary>
    /// <param name="services"></param>
    public static void SetDefaultCors(this IServiceCollection services)
    {
        _ = services;
    }

    /// <summary>
    /// 在 SAEA.Mvc 宿主上注册默认跨域中间件
    /// </summary>
    /// <param name="app">SAEA MVC 应用</param>
    public static void UseDefaultCors(this SAEAMvcApplication app)
    {
        ConsoleUtil.WriteLineWithCount("正在设置跨域", color: ConsoleColor.Green);

        var allowedOrigins = HostingOptions.Default?.AppOptions?.AllowedOrigins ?? [];
        var hasConfiguredOrigins = allowedOrigins.Length > 0;

        app.UseCors(options =>
        {
            options.ExposedHeaders = ["x-elsa-workflow-instance-id"];
            options.AllowAnyMethod = true;
            options.AllowAnyHeader = true;

            if (hasConfiguredOrigins)
            {
                options.AllowedOrigins = allowedOrigins;
                options.AllowCredentials = true;
            }
            else
            {
                options.AllowAnyOrigin = true;
            }
        });
    }
}
