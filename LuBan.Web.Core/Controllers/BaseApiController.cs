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
*命名空间：LuBan.Web.Core
*文件名： BaseApiController
*版本号： V1.0.0.0
*唯一标识：739879d4-eade-4a64-8c29-2923cd188768
*当前的用户域：yswenli
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2022/7/8 9:44:32
*描述：框架中基础控制器类
*
*=====================================================================
*修改标记
*修改时间：2026/12/30 18:30:00
*修改人： yswenli
*版本号： v2026.12.29.2
*描述：迁移到 SAEA.Mvc 宿主、过滤器、结果与认证适配
*
*****************************************************************************/

namespace LuBan.Web.Core;

/// <summary>
/// 框架中基础控制器类,
/// AllowAnonymous取消jwt较验
/// </summary>
[Route(RouteConst.ROUTE_TEMPLATE_API)]
[Authorize(AuthenticationSchemes = "Bearer")]
//[PraParameterFilter] [NoPraParameterFilter]
/// <summary>
/// 需要 JWT 认证的 API 控制器基类，统一了 API 路由模板、认证方案与接口分组。
/// </summary>
[ApiExplorerSettings(GroupName = "default")]
public abstract class BaseApiController : BaseController
{
    /// <summary>
    /// 框架中基础控制器类
    /// </summary>
    public BaseApiController() : base()
    {
    }

    /// <summary>
    /// jwt token string
    /// </summary>
    public string JwtTokenString => HttpContext.Request.GetJwtTokenString() ?? "";
}