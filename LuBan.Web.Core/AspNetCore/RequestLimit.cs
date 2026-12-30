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
*文件名： RequestLimit
*版本号： V1.0.0.0
*唯一标识：df844fa9-297d-4318-99d6-f84a22e12052
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2023/12/27 18:53:39
*描述：请求限制类
*
*=================================================
*修改标记
*修改时间：2026/12/31 14:00:00
*修改人： yswenli
*版本号： v2026.12.29.2
*描述：适配 SaeaContext 迁移到 LuBan.Web.Core.Utils 并移除独立适配层项目引用
*
*****************************************************************************/
namespace LuBan.Web.Core.AspNetCore;

/// <summary>
/// 请求限制类
/// </summary>
public static class RequestLimit
{
    /// <summary>
    /// 配置请求大小限制；实际请求体上限由 SAEA.Mvc 宿主配置承接
    /// </summary>
    /// <param name="services"></param>
    /// <param name="hostingOptions"></param>
    public static void ConfigServerHost(this IServiceCollection services, HostingOptions hostingOptions)
    {
        _ = services;
        _ = hostingOptions;
        ConsoleUtil.WriteLineWithCount("正在配置http宿主级请求限制", color: ConsoleColor.Green);
    }

    /// <summary>
    /// 配置服务信息
    /// </summary>
    /// <param name="httpContext"></param>
    public static void SetServerInfo(this SAEA.MVC.Hosting.HttpContext httpContext)
    {
        httpContext.Response.Headers["WC1TZXJ2ZXI=".ConvertToUTF8Str()] = "Q3ljbG9wc0ZyYW1ld29ya1NlcnZlcg==".ConvertToUTF8Str();
        httpContext.Response.Headers["WC1EZXZlbG9wZWQtQnk=".ConvertToUTF8Str()] = "eXN3ZW5saQ==".ConvertToUTF8Str();
    }

    /// <summary>
    /// 是否启用大文件的分段获取
    /// </summary>
    /// <param name="app"></param>
    /// <param name="hostingOptions"></param>
    /// <returns></returns>
    public static SAEAMvcApplication SetEnablePartialRequest(this SAEAMvcApplication app, HostingOptions hostingOptions)
    {
        if (!hostingOptions.AppOptions.EnablePartialRequest)
        {
            return app.Use(async (context, next) =>
            {
                if (context.Request.Headers.ContainsKey("Range"))
                {
                    await SaeaContext.WriteResponseAsync(context, "Scope request not supported", statusCode: 200, contentType: "text/plain; charset=utf-8");
                    return;
                }
                await next();
            });
        }
        return app;
    }

    /// <summary>
    /// 配置服务信息
    /// </summary>
    /// <param name="app"></param>
    /// <returns></returns>
    public static SAEAMvcApplication SetServerInfo(this SAEAMvcApplication app)
    {
        return app.Use(async (context, next) =>
        {
            await next();
            context.SetServerInfo();
        });
    }

    /// <summary>
    /// 兼容保留的端点配置入口，SAEA.Mvc 在请求管道内自动完成路由与端点执行
    /// </summary>
    /// <param name="app"></param>
    /// <param name="hostingOptions"></param>
    /// <returns></returns>
    public static SAEAMvcApplication SetEndPoints(this SAEAMvcApplication app, HostingOptions hostingOptions)
    {
        _ = hostingOptions;
        return app;
    }
}
