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
*命名空间：LuBan.Web.Core.Jwt
*文件名： AuthorizationMiddlewareResultHandler
*版本号： V1.0.0.0
*唯一标识：c30372aa-f50e-4a1b-a505-fa2cdc9c3361
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2025/12/2 15:28:17
*描述：处理jwt登录逻辑
*
*=================================================
*修改标记
*修改时间：2026/12/30 18:30:00
*修改人： yswenli
*版本号： v2026.12.29.2
*描述：迁移到 SAEA.Mvc 宿主、过滤器、结果与认证适配
*
*****************************************************************************/
namespace LuBan.Web.Core.Jwt;

/// <summary>
/// 处理jwt登录逻辑
/// </summary>
public class AuthorizationMiddlewareResultHandler
{
    /// <summary>
    /// 处理jwt登录逻辑
    /// </summary>
    /// <param name="context">当前请求上下文</param>
    /// <param name="isAuthenticated">JWT 是否已认证通过</param>
    /// <returns>接管时返回 401/403 JSON 结果；认证与用户状态都有效时返回 null 继续执行</returns>
    public static Task<SAEA.MVC.Results.ActionResult> HandleAsync(SAEA.MVC.Hosting.HttpContext context, bool isAuthenticated)
    {
        if (!isAuthenticated)
        {
            return Task.FromResult<SAEA.MVC.Results.ActionResult>(CreateJsonResult(new Fail<string>("当前操作未登录，请先登录", 401).ToJson(), HttpStatusCode.Unauthorized));
        }

        if (SessionUser.UserId < 1 || SessionUser.CurrentUser == null || SessionUser.CurrentUser.Status != EnumEnableStatus.Enable)
        {
            return Task.FromResult<SAEA.MVC.Results.ActionResult>(CreateJsonResult(new Fail<string>("当前登录用户不存在或已被禁用", 403).ToJson(), HttpStatusCode.Forbidden));
        }

        return Task.FromResult<SAEA.MVC.Results.ActionResult>(null!);
    }

    /// <summary>
    /// 构建 JSON 状态响应结果
    /// </summary>
    /// <param name="json">JSON 正文</param>
    /// <param name="status">HTTP 状态码</param>
    /// <returns>内容结果</returns>
    private static ContentResult CreateJsonResult(string json, HttpStatusCode status)
    {
        return new ContentResult(json, status)
        {
            ContentType = "application/json; charset=utf-8"
        };
    }
}
