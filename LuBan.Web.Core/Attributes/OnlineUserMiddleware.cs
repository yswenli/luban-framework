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
*公司名称：Walle
*命名空间：LuBan.Web.Core.Attributes
*文件名： OnlineUserMiddleware
*版本号： V1.0.0.0
*唯一标识：0506282b-82ec-4dd9-aede-99d02655c571
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/7/6
*描述：在线用户验证中间件
*
*=================================================
*修改标记
*修改时间：2026/12/30 18:30:00
*修改人： yswenli
*版本号： v2026.12.29.2
*描述：迁移到 SAEA.Mvc 宿主、过滤器、结果与认证适配
*
*****************************************************************************/
namespace LuBan.Web.Core.Attributes;

/// <summary>
/// 在线用户验证中间件
/// </summary>
public class OnlineUserMiddleware : IAsyncResourceFilter
{
    private const int CacheExpiredSeconds = 30;

    /// <summary>
    /// 在线用户校验
    /// </summary>
    /// <param name="context">资源过滤器上下文</param>
    /// <param name="next">下游执行委托</param>
    /// <returns></returns>
    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        var metadata = context.ActionDescriptor?.EndpointMetadata;
        if (metadata != null && metadata.Any(m => m is AllowAnonymousAttribute))
        {
            await next();
            return;
        }

        var userId = SessionUser.UserId;
        if (userId == 0)
        {
            await next();
            return;
        }

        var tenantId = SessionUser.TenantId;
        var cacheKey = $"{CacheConst.KeyUserOnline}{tenantId}:{userId}";
        try
        {
            var session = MemoryCache.Instance.Get<OnlineUserSession>(cacheKey);
            if (session == null)
            {
                session = await OnlineUserStoreProvider.Store.ReadAsync(tenantId, userId);
            }
            var expireSeconds = HostingOptions.Default.AppOptions.JwtAuthConfig?.AccessExpiration ?? 7200;
            if (session == null || session.LastActiveTime.AddSeconds(expireSeconds) < DateTime.UtcNow)
            {
                SetUnauthorized(context);
                return;
            }
            await OnlineUserStoreProvider.Store.RefreshAsync(tenantId, userId);
            session.LastActiveTime = DateTime.UtcNow;
            var cacheSeconds = Math.Min(expireSeconds, CacheExpiredSeconds);
            MemoryCache.Instance.Set(cacheKey, session, TimeSpan.FromSeconds(cacheSeconds));
            await next();
        }
        catch (FriendlyException)
        {
            SetUnauthorized(context);
        }
        catch (Exception ex)
        {
            Logger.Error($"在线用户验证系统错误：{cacheKey}", ex);
            context.Result = new ContentResult(new Fail<string>("系统错误，请稍后重试", 500).ToJson(), HttpStatusCode.InternalServerError)
            {
                ContentType = "application/json; charset=utf-8"
            };
        }
    }

    /// <summary>
    /// 设置未登录响应结果
    /// </summary>
    /// <param name="context">资源过滤器上下文</param>
    static void SetUnauthorized(ResourceExecutingContext context)
    {
        context.Result = new ContentResult(new Fail<string>("当前操作未登录或会话已过期，请重新登录", 401).ToJson(), HttpStatusCode.Unauthorized)
        {
            ContentType = "application/json; charset=utf-8"
        };
    }
}

/// <summary>
/// 在线用户验证中间件扩展
/// </summary>
public static class OnlineUserMiddlewareExtensions
{
    /// <summary>
    /// 在启用在线用户配置时注册在线用户校验全局过滤器
    /// </summary>
    /// <param name="app"></param>
    /// <returns></returns>
    public static SAEAMvcApplication UseOnlineUserMiddleware(this SAEAMvcApplication app)
    {
        if (HostingOptions.Default.AppOptions.OnlineUser.Enabled)
        {
            app.Filters.Add<OnlineUserMiddleware>();
        }
        return app;
    }
}
