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
*命名空间：LuBan.Web.Core.Swagger
*文件名： SwaggerJwtFilter
*版本号： V1.0.0.0
*唯一标识：e8d6e625-9cff-4c41-9986-300e94b5e614
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2024/7/26 14:27:51
*描述：自动添加Authorization到Header里面去
*
*=================================================
*修改标记
*修改时间：2026/12/31 16:00:00
*修改人： yswenli
*版本号： v2026.12.29.2
*描述：改为实现 SAEA.MVC 原生 IOpenApiOperationFilter
*
*****************************************************************************/
namespace LuBan.Web.Core.Swagger;

/// <summary>
/// 自动添加Authorization到Header里面去
/// </summary>
public class SwaggerJwtFilter : IOpenApiOperationFilter
{
    /// <summary>
    /// 为需要鉴权的接口补充 401/403 响应说明
    /// </summary>
    /// <param name="operation">待修改的 OpenAPI 操作</param>
    /// <param name="context">操作上下文</param>
    public void Apply(OpenApiOperation operation, OpenApiOperationContext context)
    {
        var methodInfo = context?.ApiDescription?.ActionMethod;
        var controllerType = context?.ApiDescription?.ControllerType;
        if (methodInfo == null || controllerType == null) return;

        var isNotAuth = methodInfo.AttributeHasEffect<AllowAnonymousAttribute, AuthorizeAttribute>();
        if (!isNotAuth)
        {
            isNotAuth = controllerType.AttributeHasEffect<AllowAnonymousAttribute, AuthorizeAttribute>();
        }

        if (isNotAuth) return;
        if (operation?.Responses == null) return;

        //添加默认的jwt示例
        if (!operation.Responses.ContainsKey("401"))
        {
            operation.Responses.Add("401", new OpenApiResponse { Description = "Unauthorized. 当前请求需要在Header中传入jwt" });
        }
        if (!operation.Responses.ContainsKey("403"))
        {
            operation.Responses.Add("403", new OpenApiResponse { Description = "Forbidden. 当前请求权限不足" });
        }
    }
}
