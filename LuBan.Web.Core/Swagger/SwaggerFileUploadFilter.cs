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
*命名空间：LuBan.Web.Core.Swagger
*文件名： SwaggerFileUploadFilter
*版本号： V1.0.0.0
*唯一标识：75e90abb-2348-40dd-9a39-d61fdabaf5d7
*当前的用户域：yswenli
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2022/6/22 9:08:38
*描述：上传文件参数
*
*=====================================================================
*修改标记
*修改时间：2026/12/31 16:00:00
*修改人： yswenli
*版本号： v2026.12.29.2
*描述：改为实现 SAEA.MVC 原生 IOpenApiOperationFilter
*
*****************************************************************************/
namespace LuBan.Web.Core.Swagger;

/// <summary>
/// 上传文件参数
/// </summary>
public class SwaggerFileUploadFilter : IOpenApiOperationFilter
{
    /// <summary>
    /// 添加上传文件参数
    /// </summary>
    /// <param name="operation">待修改的 OpenAPI 操作</param>
    /// <param name="context">操作上下文</param>
    public void Apply(OpenApiOperation operation, OpenApiOperationContext context)
    {
        var apiDescription = context?.ApiDescription;
        if (apiDescription == null) return;

        var parameters = apiDescription.ActionDescriptor?.Parameters;
        if (parameters != null && parameters.Any(w => w.ParameterType == typeof(IFormFile)))
        {
            operation.RequestBody = BuildRequestBody("file");
        }
        else if (parameters != null && parameters.Any(w => w.ParameterType == typeof(IFormCollection) || w.ParameterType == typeof(List<IFormFile>) || w.ParameterType == typeof(IFormFileCollection)))
        {
            operation.RequestBody = BuildRequestBody("file1", "file2", "file3");
        }

        var metas = apiDescription.EndpointMetadata;
        if (metas != null && metas.Any(q => q is SwaggerUIUploadFileAttribute))
        {
            operation.RequestBody = BuildRequestBody("file");
        }

        if (metas != null && metas.Any(q => q is SwaggerUIUploadFilesAttribute))
        {
            operation.RequestBody = BuildRequestBody("file1", "file2", "file3");
        }
    }

    /// <summary>
    /// 构建 multipart/form-data 请求体
    /// </summary>
    /// <param name="fileNames">文件字段名列表</param>
    /// <returns>请求体</returns>
    static OpenApiRequestBody BuildRequestBody(params string[] fileNames)
    {
        var schema = new Dictionary<string, IOpenApiSchema>();
        foreach (var fileName in fileNames)
        {
            schema[fileName] = new OpenApiSchema { Description = "Select file", Type = JsonSchemaType.String, Format = "binary" };
        }

        var content = new Dictionary<string, OpenApiMediaType>
        {
            ["multipart/form-data"] = new OpenApiMediaType
            {
                Schema = new OpenApiSchema { Type = JsonSchemaType.Object, Properties = schema }
            }
        };

        return new OpenApiRequestBody { Content = (IDictionary<string, IOpenApiMediaType>)content };
    }
}

/// <summary>
/// 在swagger界面上显示上传文件
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public class SwaggerUIUploadFileAttribute : Attribute
{

}
/// <summary>
/// 在swagger界面上显示上传多个文件
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public class SwaggerUIUploadFilesAttribute : Attribute
{

}
