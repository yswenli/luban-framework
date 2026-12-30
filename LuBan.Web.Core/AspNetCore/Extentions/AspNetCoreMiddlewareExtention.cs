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
*命名空间：LuBan.Web.Core.AspNetCore.Extentions
*文件名： AspNetCoreMiddlewareExtention
*版本号： V1.0.0.0
*唯一标识：f2290534-2277-4fea-929d-381de5abe6fb
*当前的用户域：yswenli
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2022/7/8 9:34:00
*描述：中间件扩展类
*
*=====================================================================
*修改标记
*修改时间：2026/12/30 18:30:00
*修改人： yswenli
*版本号： v2026.12.29.2
*描述：迁移到 SAEA.Mvc 宿主、过滤器、结果与认证适配
*
*****************************************************************************/
namespace LuBan.Web.Core.AspNetCore.Extentions;

/// <summary>
/// 中间件扩展类
/// </summary>
public sealed class AspNetCoreMiddlewareExtention
{
    RequestDelegate _next;
    Action<SAEA.MVC.Hosting.HttpContext> _onInvoking;
    Action<SAEA.MVC.Hosting.HttpContext> _onInvoked;

    /// <summary>
    /// 中间件扩展类
    /// </summary>
    /// <param name="nextDelegate"></param>
    /// <param name="onInvoking"></param>
    /// <param name="onInvoked"></param>
    public AspNetCoreMiddlewareExtention(RequestDelegate nextDelegate,
        Action<SAEA.MVC.Hosting.HttpContext> onInvoking,
        Action<SAEA.MVC.Hosting.HttpContext> onInvoked)
    {
        _next = nextDelegate;
        _onInvoking = onInvoking;
        _onInvoked = onInvoked;
    }

    /// <summary>
    /// 处理
    /// </summary>
    /// <param name="httpContext"></param>
    /// <returns></returns>
    public async Task Invoke(SAEA.MVC.Hosting.HttpContext httpContext)
    {
        _onInvoking?.Invoke(httpContext);
        if (_next != null)
            await _next.Invoke(httpContext);
        _onInvoked?.Invoke(httpContext);
    }
}

/// <summary>
/// 中间件扩展类
/// </summary>
public static class AspNetCoreMiddlewareExtionsService
{
    /// <summary>
    /// 中间件扩展类
    /// </summary>
    /// <param name="app"></param>
    /// <param name="onInvoking"></param>
    /// <param name="onInvoked"></param>
    public static void AddCustomerMiddleware(this IApplicationBuilder app,
        Action<SAEA.MVC.Hosting.HttpContext> onInvoking,
        Action<SAEA.MVC.Hosting.HttpContext> onInvoked)
    {
        app.Use(next => new AspNetCoreMiddlewareExtention(next, onInvoking, onInvoked).Invoke);
    }
}
