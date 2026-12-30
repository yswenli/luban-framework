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
*命名空间：LuBan.Web.Core.AspNetCore.Extentions
*文件名： StaticFileMiddlewareExtention
*版本号： V1.0.0.0
*唯一标识：329f17e1-609c-413b-868e-2693f42a9681
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2024/8/7 10:08:51
*描述：在配置中指定静态文件目录
*
*=================================================
*修改标记
*修改时间：2026/12/30 18:30:00
*修改人： yswenli
*版本号： v2026.12.29.2
*描述：迁移到 SAEA.Mvc 宿主、过滤器、结果与认证适配
*
*****************************************************************************/
namespace LuBan.Web.Core.AspNetCore.Extentions;

/// <summary>
/// 静态文件中间件扩展，按配置注册默认与自定义静态目录并对后台路径做登录校验。
/// </summary>
public static class StaticFileMiddlewareExtention
{
    /// <summary>
    /// 在配置中指定静态文件目录
    /// </summary>
    /// <param name="app"></param>
    /// <param name="env"></param>
    /// <param name="hostingOptions"></param>
    /// <returns></returns>
    public static SAEAMvcApplication SetStaticFileConfig(this SAEAMvcApplication app, HostEnvironment env, HostingOptions hostingOptions)
    {
        if (hostingOptions.AppOptions.UserStaticPath)
        {
            // 根目录指向默认wwwroot目录，并校验需要登录后的文件访问
            var webRoot = string.IsNullOrEmpty(env.WebRootPath) ? Path.Combine(env.ContentRootPath, "wwwroot") : env.WebRootPath;
            app.UseStaticFiles(options =>
            {
                options.PhysicalPath = webRoot;
                options.RequestPath = "/";
                options.OnPrepareResponse = c =>
                {
                    var path = LuBan.Web.SaeaAdapter.SaeaContext.GetRequestPath(c.HttpContext);
                    if (string.IsNullOrEmpty(path)) return;
                    if (path.StartsWith("/admin/", StringComparison.OrdinalIgnoreCase) && !path.StartsWith("/admin/#/login", StringComparison.OrdinalIgnoreCase))
                    {
                        if (SessionUser.UserId < 1 || SessionUser.CurrentUser == null || SessionUser.CurrentUser.Status != EnumEnableStatus.Enable)
                        {
                            c.Result = new RedirectResult("/admin/#/login");
                        }
                    }
                };
            });

            // 自定义其它静态目录
            if (hostingOptions.AppOptions.StaticPaths != null && hostingOptions.AppOptions.StaticPaths.Length > 0)
            {
                foreach (var path in hostingOptions.AppOptions.StaticPaths)
                {
                    if (string.IsNullOrEmpty(path) || path == "wwwroot") continue;
                    var staticPath = Path.Combine(env.ContentRootPath, path);
                    Directory.CreateDirectory(staticPath);
                    var requestPath = "/" + path.TrimStart('/');
                    app.UseStaticFiles(options =>
                    {
                        options.PhysicalPath = staticPath;
                        options.RequestPath = requestPath;
                    });
                }
            }
        }
        return app;
    }
}
