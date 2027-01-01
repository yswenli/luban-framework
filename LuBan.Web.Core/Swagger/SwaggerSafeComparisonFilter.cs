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
*文件名： SwaggerSafeComparisonFilter
*版本号： V1.0.0.0
*唯一标识：031bced5-c17a-4d7a-aa5f-b427ff2a7753
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2023/6/7 19:35:57
*描述：swagger中安全较验header值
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
/// swagger中安全较验header值
/// </summary>
public class SwaggerSafeComparisonFilter : IOpenApiOperationFilter
{
    /// <summary>
    /// 校验headers
    /// </summary>
    /// <param name="operation">待修改的 OpenAPI 操作</param>
    /// <param name="context">操作上下文</param>
    public void Apply(OpenApiOperation operation, OpenApiOperationContext context)
    {
        var appOptions = HostingOptions.Default.AppOptions;

        //禁用了安全参数检查
        if (appOptions == null || appOptions.DisableSafeComparisonFilter)
        {
            return;
        }

        var metas = context?.ApiDescription?.EndpointMetadata;
        var isSafeComparison = false;
        var allowUnSafeComparison = false;
        var allowUnSafe = false;
        if (metas != null)
        {
            foreach (var item in metas)
            {
                if (item is AraParameterFilterAttribute)
                {
                    isSafeComparison = true;
                }
                if (item is NoAraParameterFilterAttribute)
                {
                    allowUnSafeComparison = true;
                    allowUnSafe = true;
                }
            }
        }

        if (isSafeComparison && !allowUnSafeComparison && !allowUnSafe)
        {
            if (operation.Parameters == null)
                operation.Parameters = new List<IOpenApiParameter>();

            operation.Parameters.Add(new OpenApiParameter
            {
                Name = "timestamp",
                In = ParameterLocation.Header,
                Description = "时间戳，用于校验有效期",
                Required = true,
                Schema = new OpenApiSchema
                {
                    Type = JsonSchemaType.String,
                    Default = JsonValue.Create(Common.DateTimeUtil.Now.ToUnixTimeStamp(false).ToString())
                }
            });
            operation.Parameters.Add(new OpenApiParameter
            {
                Name = "nonce",
                In = ParameterLocation.Header,
                Description = "随机码，用于防重",
                Required = true,
                Schema = new OpenApiSchema
                {
                    Type = JsonSchemaType.String,
                    Default = JsonValue.Create(GuidUtil.New)
                }
            });
            operation.Parameters.Add(new OpenApiParameter
            {
                Name = "signature",
                In = ParameterLocation.Header,
                Description = "内容md5签名,注意签名规则",
                Required = true,
                Schema = new OpenApiSchema
                {
                    Type = JsonSchemaType.String,
                    Default = JsonValue.Create("yswenli".GetMD5Str())
                }
            });
        }
    }
}
