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
*公司名称：yswenli
*命名空间：LuBan.Web.Core.Swagger
*文件名： SwaggerDisplayNameFilter
*版本号： V1.0.0.0
*唯一标识：a1e7f8c2-3b4d-5e6f-7a8b-9c0d1e2f3a4b
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/8/25
*描述：Swagger 显示 DisplayNameAttribute 特性值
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
/// Swagger 显示 DisplayNameAttribute 特性值
/// </summary>
public class SwaggerDisplayNameFilter : IOpenApiOperationFilter
{
    /// <summary>
    /// 将 DisplayNameAttribute 的值应用到 OpenAPI 操作的 Summary
    /// </summary>
    /// <param name="operation">待修改的 OpenAPI 操作</param>
    /// <param name="context">操作上下文</param>
    public void Apply(OpenApiOperation operation, OpenApiOperationContext context)
    {
        var methodInfo = context?.ApiDescription?.ActionMethod;
        if (methodInfo == null) return;

        var displayName = methodInfo
            .GetCustomAttributes(typeof(DisplayNameAttribute), false)
            .FirstOrDefault() as DisplayNameAttribute;

        if (displayName != null && !string.IsNullOrWhiteSpace(displayName.DisplayName))
        {
            operation.Summary = displayName.DisplayName;
        }
    }
}
