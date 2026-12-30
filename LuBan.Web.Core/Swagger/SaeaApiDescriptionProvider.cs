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
*文件名： SaeaApiDescriptionProvider
*版本号： v2026.12.29.2
*唯一标识：e8b0a3c9-2a6b-4c1d-8e5f-6a7b8c9d0e1f
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/12/30 12:00:00
*描述：将 SAEA.Mvc API 元数据适配为 Swashbuckle 可消费的 ASP.NET Core ApiDescription
*
*=================================================
*修改标记
*修改时间：2026/12/30 12:00:00
*修改人： yswenli
*版本号： v2026.12.29.2
*描述：新增，桥接 ApiMetadataProvider 与 SwaggerGenerator
*
*****************************************************************************/
using System.Reflection;

using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using MvcApiDescription = Microsoft.AspNetCore.Mvc.ApiExplorer.ApiDescription;
using MvcApiDescriptionGroup = Microsoft.AspNetCore.Mvc.ApiExplorer.ApiDescriptionGroup;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Routing;
using MvcApiParameterDescription = Microsoft.AspNetCore.Mvc.ApiExplorer.ApiParameterDescription;
using MvcApiResponseType = Microsoft.AspNetCore.Mvc.ApiExplorer.ApiResponseType;
using Microsoft.AspNetCore.Routing;

namespace LuBan.Web.Core.Swagger;

/// <summary>
/// 将 SAEA.Mvc API 元数据适配为 Swashbuckle 可消费的 ASP.NET Core ApiDescription
/// </summary>
internal sealed class SaeaApiDescriptionProvider : IApiDescriptionGroupCollectionProvider
{
    private int _version;

    private static readonly IModelMetadataProvider MetadataProvider = new EmptyModelMetadataProvider();

    /// <summary>
    /// 按分组输出的 API 描述集合
    /// </summary>
    public ApiDescriptionGroupCollection ApiDescriptionGroups
    {
        get
        {
            var groups = BuildGroups();
            return new ApiDescriptionGroupCollection(groups, Interlocked.Increment(ref _version));
        }
    }

    /// <summary>
    /// 从当前 SAEA 应用元数据构建分组集合
    /// </summary>
    /// <returns>适配后的分组集合</returns>
    private static List<MvcApiDescriptionGroup> BuildGroups()
    {
        var app = SwaggerConfigureService.Application;
        if (app == null) return [];

        var groups = ApiMetadataProvider.GetApiDescriptionGroups(app);
        var result = new List<MvcApiDescriptionGroup>(groups.Count);

        foreach (var group in groups)
        {
            var items = new List<MvcApiDescription>(group.Items.Count);
            foreach (var description in group.Items)
            {
                var adapted = Adapt(description);
                if (adapted != null) items.Add(adapted);
            }
            if (items.Count > 0)
                result.Add(new MvcApiDescriptionGroup(group.Name, items));
        }

        return result;
    }

    /// <summary>
    /// 将单个 SAEA API 描述适配为 ASP.NET Core ApiDescription
    /// </summary>
    /// <param name="description">SAEA API 描述</param>
    /// <returns>适配后的描述；无法适配时返回 null</returns>
    private static MvcApiDescription? Adapt(SAEA.MVC.ApiExplorer.ApiDescription description)
    {
        var action = description.ActionMethod;
        var controllerType = description.ControllerType;
        if (action == null || controllerType == null) return null;

        var actionDescriptor = new ControllerActionDescriptor
        {
            ControllerName = description.ControllerName,
            ActionName = description.ActionName,
            MethodInfo = action,
            ControllerTypeInfo = System.Reflection.IntrospectionExtensions.GetTypeInfo(controllerType),
            DisplayName = $"{controllerType.Name}.{description.ActionName}",
            AttributeRouteInfo = new AttributeRouteInfo
            {
                Template = NormalizeTemplate(description.RouteTemplate)
            }
        };

        actionDescriptor.RouteValues["controller"] = description.ControllerName;
        actionDescriptor.RouteValues["action"] = description.ActionName;

        var endpointMetadata = new List<object>();
        if (description.EndpointMetadata != null)
        {
            foreach (var item in description.EndpointMetadata)
                endpointMetadata.Add(item);
        }
        endpointMetadata.Add(new HttpMethodMetadata(new[] { description.HttpMethod }));
        actionDescriptor.EndpointMetadata = endpointMetadata;

        var parameterDescriptors = new List<ParameterDescriptor>();
        var apiParameters = new List<MvcApiParameterDescription>();

        foreach (var parameter in description.ParameterDescriptions)
        {
            var source = MapSource(parameter, description.HttpMethod);
            var descriptor = new ParameterDescriptor
            {
                Name = parameter.BindingName ?? parameter.Name,
                ParameterType = parameter.ParameterType
            };
            parameterDescriptors.Add(descriptor);

            var apiParameter = new MvcApiParameterDescription
            {
                Name = parameter.BindingName ?? parameter.Name,
                Type = parameter.ParameterType,
                Source = source,
                IsRequired = parameter.IsRequired,
                ParameterDescriptor = descriptor,
                ModelMetadata = MetadataProvider.GetMetadataForType(parameter.ParameterType)
            };
            if (parameter.ParameterInfo != null)
                apiParameter.DefaultValue = parameter.ParameterInfo.HasDefaultValue ? parameter.ParameterInfo.DefaultValue : null;
            apiParameters.Add(apiParameter);
        }

        // 保持反射形参顺序，SwaggerGenerator 用 ActionDescriptor.Parameters 推断请求体
        foreach (var reflectParameter in action.GetParameters())
        {
            if (reflectParameter.ParameterType == typeof(CancellationToken)) continue;
            if (parameterDescriptors.Any(p => string.Equals(p.Name, reflectParameter.Name, StringComparison.OrdinalIgnoreCase))) continue;
            parameterDescriptors.Add(new ParameterDescriptor
            {
                Name = reflectParameter.Name ?? string.Empty,
                ParameterType = reflectParameter.ParameterType
            });
        }
        actionDescriptor.Parameters = parameterDescriptors;

        var apiDescription = new MvcApiDescription
        {
            GroupName = description.GroupName,
            RelativePath = description.RelativePath,
            HttpMethod = description.HttpMethod,
            ActionDescriptor = actionDescriptor
        };

        foreach (var parameter in apiParameters)
            apiDescription.ParameterDescriptions.Add(parameter);

        foreach (var format in description.SupportedRequestFormats)
            apiDescription.SupportedRequestFormats.Add(new ApiRequestFormat { MediaType = format });

        foreach (var response in description.SupportedResponseTypes)
        {
            apiDescription.SupportedResponseTypes.Add(new MvcApiResponseType
            {
                Type = response.IsVoid ? typeof(void) : response.ResponseType,
                StatusCode = response.StatusCode,
                IsDefaultResponse = false,
                ApiResponseFormats = new List<ApiResponseFormat>
                {
                    new ApiResponseFormat { MediaType = "application/json" }
                }
            });
        }

        return apiDescription;
    }

    /// <summary>
    /// 归一化路由模板，去掉前导斜杠以匹配原分组判断
    /// </summary>
    /// <param name="template">SAEA 归一化模板</param>
    /// <returns>不带前导斜杠的模板</returns>
    private static string NormalizeTemplate(string template)
    {
        if (string.IsNullOrEmpty(template)) return string.Empty;
        if (template == "/") return string.Empty;
        return template.TrimStart('/');
    }

    /// <summary>
    /// 将 SAEA 参数来源映射为 ASP.NET Core 绑定来源，未显式标注时按类型和动词推断
    /// </summary>
    /// <param name="parameter">SAEA 参数描述</param>
    /// <param name="httpMethod">HTTP 动词</param>
    /// <returns>ASP.NET Core 绑定来源</returns>
    private static BindingSource MapSource(SAEA.MVC.ApiExplorer.ApiParameterDescription parameter, string httpMethod)
    {
        switch (parameter.Source)
        {
            case SAEA.MVC.ApiExplorer.ApiParameterSource.Query:
                return BindingSource.Query;
            case SAEA.MVC.ApiExplorer.ApiParameterSource.Form:
                return BindingSource.Form;
            case SAEA.MVC.ApiExplorer.ApiParameterSource.Route:
                return BindingSource.Path;
            case SAEA.MVC.ApiExplorer.ApiParameterSource.Header:
                return BindingSource.Header;
            case SAEA.MVC.ApiExplorer.ApiParameterSource.Body:
                return BindingSource.Body;
            case SAEA.MVC.ApiExplorer.ApiParameterSource.Services:
                return BindingSource.Services;
            case SAEA.MVC.ApiExplorer.ApiParameterSource.FormFile:
                return BindingSource.FormFile;
            default:
                if (parameter.IsFormFile) return BindingSource.FormFile;
                var isMutating = string.Equals(httpMethod, "POST", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(httpMethod, "PUT", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(httpMethod, "PATCH", StringComparison.OrdinalIgnoreCase);
                if (isMutating && !IsSimpleType(parameter.ParameterType)) return BindingSource.Body;
                return BindingSource.Query;
        }
    }

    /// <summary>
    /// 判断类型是否按简单参数处理
    /// </summary>
    /// <param name="type">参数类型</param>
    /// <returns>是简单类型时返回 true</returns>
    private static bool IsSimpleType(Type type)
    {
        if (type == null) return false;
        return type == typeof(string) || type.IsPrimitive || type == typeof(decimal) || type.IsEnum
            || Nullable.GetUnderlyingType(type) != null || type == typeof(DateTime) || type == typeof(Guid);
    }
}
