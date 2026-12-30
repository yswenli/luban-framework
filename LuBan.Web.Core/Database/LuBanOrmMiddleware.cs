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
*命名空间：LuBan.Web.Core.Database
*文件名： LuBanOrmMiddleware
*版本号： V1.0.0.0
*唯一标识：b8b768c0-d09f-4fff-a2af-91142a5102d0
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2025/11/12 19:22:48
*描述：LuBanOrmMiddleware,数据范围权限： 仅本人数据、本部门数据、本部门及以下数据、本机构数据、本机构及以下数据、全部数据
*
*=================================================
*修改标记
*修改时间：2026/12/30 18:30:00
*修改人： yswenli
*版本号： v2026.12.29.2
*描述：迁移到 SAEA.Mvc 宿主、过滤器、结果与认证适配
*
*****************************************************************************/
namespace LuBan.Web.Core.Database;

/// <summary>
/// LuBanOrmMiddleware,
/// 数据范围权限： 仅本人数据、本部门数据、本部门及以下数据、本机构数据、本机构及以下数据、全部数据
/// </summary>
internal class LuBanOrmMiddleware : IAsyncResourceFilter
{
    /// <summary>
    /// 数据范围权限校验
    /// </summary>
    /// <param name="context">资源过滤器上下文</param>
    /// <param name="next">下游执行委托</param>
    /// <returns></returns>
    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        var metadata = context.ActionDescriptor?.EndpointMetadata;
        if (metadata == null || !metadata.Any(m => m is IgnoreDataScopePermissionAttribute))
        {
            try
            {
                if (DiContainer.Instance.GetRequiredService<ISqlSugarClient>() is not SqlSugarScope client)
                    throw new InvalidOperationException("LuBanOrm初始化失败，未配置LuBanORM");
                client.CurrentConnectionConfig.IsAutoCloseConnection = true;
                var provider = client.GetConnectionScope(client.CurrentConnectionConfig.ConfigId);
                DataScopePermissionFilter.SetOrgDataScopeFilter(provider!);
            }
            catch (Exception ex)
            {
                Logger.Error("数据范围权限过滤器异常，已拒绝该请求", ex);
                if (context.HttpContext.HasStarted) return;
                context.Result = new ContentResult("{\"success\":false,\"msg\":\"数据范围权限校验失败，拒绝访问\"}", HttpStatusCode.Forbidden)
                {
                    ContentType = "application/json; charset=utf-8"
                };
                return;
            }
        }

        await next();
    }
}
