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
*文件名： SwaggerConfigureService
*版本号： V1.0.0.0
*唯一标识：81450c9c-daeb-4e11-b892-df8527f8a971
*当前的用户域：yswenli
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2022/7/14 14:06:59
*描述：Swagger Doc配置
*
*=====================================================================
*修改标记
*修改时间：2026/12/30 18:30:00
*修改人： yswenli
*版本号： v2026.12.29.2
*描述：迁移到 SAEA.Mvc 宿主、过滤器、结果与认证适配
*
*****************************************************************************/
namespace LuBan.Web.Core.Swagger;

#nullable disable warnings

using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;

/// <summary>
/// Swagger Doc配置
/// </summary>
public static class SwaggerConfigureService
{
    /// <summary>
    /// 当前由 ServiceHost 创建的 SAEA MVC 应用实例，供 Swagger 元数据适配器读取控制器与路由
    /// </summary>
    internal static SAEAMvcApplication Application { get; set; }

    /// <summary>
    /// 注册 Swashbuckle 服务注册期需要的 IWebHostEnvironment 适配器
    /// </summary>
    /// <param name="services">服务集合</param>
    /// <param name="environment">SAEA 宿主环境</param>
    public static void AddSwaggerHostEnvironment(this IServiceCollection services, HostEnvironment environment)
    {
        if (environment == null) throw new ArgumentNullException(nameof(environment));
        services.TryAddSingleton<Microsoft.AspNetCore.Hosting.IWebHostEnvironment>(
            new SwaggerHostEnvironmentAdapter(environment));
    }

    /// <summary>
    /// 设置配置swagger
    /// </summary>
    /// <param name="services"></param>
    /// <param name="hostingOptions"></param>
    public static void AddSwaggerDocGen(this IServiceCollection services, HostingOptions hostingOptions)
    {
        if (hostingOptions.AppOptions.DisableSwagger)
        {
            return;
        }
        ConsoleUtil.WriteLineWithCount("正在加载Swagger API文档", color: ConsoleColor.Green);

        services.AddSingleton<IApiDescriptionGroupCollectionProvider, SaeaApiDescriptionProvider>();

        services.AddSwaggerGen(options =>
        {
            var servers = options.SwaggerGeneratorOptions.Servers;

            options.SwaggerGeneratorOptions.Servers.Add(new OpenApiServer
            {
                Url = hostingOptions.Domain,
                Description = "配置的域名地址"
            });

            var docUrl = $"{WebApp.ReadArgs<string>("urls")}";
            var sdkUrl = string.Empty;
            if (docUrl.IsNullOrEmpty())
            {
                docUrl = hostingOptions.AppOptions.Urls[0];
            }
            sdkUrl = docUrl + "/jssdk?documents=";
            docUrl += "/download?documents=";
            var env = WebApp.ReadArgs<string>("environment");
            if (env.IsNotNullOrEmpty())
            {
                docUrl = $"{hostingOptions.Domain}/download?documents=";
                sdkUrl = $"{hostingOptions.Domain}/jssdk?documents=";
            }

            foreach (var item in SwaggerGroupInfo.Default.Values)
            {
                options.SwaggerDoc(item.GroupName,
                    new OpenApiInfo
                    {
                        Title = item.Title,
                        Version = item.Version,
                        Description = $"{ConfigUtil.GetServiceName()} ，点击<a href='{sdkUrl}{item.GroupName}' target='_blank'>这里</a>下载{item.Title} js sdk",
                        Contact = new OpenApiContact
                        {
                            Email = "yswenli@outlook.com",
                            Name = "Contact",
                            Url = new Uri("https://yswenli.cnblogs.com/"),
                        },
                        License = new OpenApiLicense()
                        {
                            Name = $"⬇️下载 {item.Title}文档",
                            Url = new Uri(docUrl + item.GroupName)
                        }
                    });
            }
            options.SchemaFilter<ExcludeKeyValuePairSchemaFilter>();
            options.DocumentFilter<RemoveGenericSchemaDocumentFilter>();

            var currentAssemblies = AppDomain.CurrentDomain.GetAssemblies()
                .Where(a => !string.IsNullOrEmpty(a.FullName))
                .Where(a =>
                    a.FullName.StartsWith("WebApplication1") ||
                    a.FullName.StartsWith("LuBanFramework") ||
                    a.FullName.StartsWith("System"))
                .Distinct();

            foreach (var assembly in currentAssemblies)
            {
                if (!hostingOptions.AppOptions.DisableSwagger)
                {
                    try
                    {
                        var location = string.IsNullOrEmpty(assembly.Location) ? null : assembly.Location;
                        if (location != null)
                        {
                            var xmlPath = location.Replace(".dll", ".xml").Replace(".exe", ".xml");
                            if (FileUtil.Exists(xmlPath))
                            {
                                options.IncludeXmlComments(xmlPath, true);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        Logger.Warn("swagger加载xml失败", ex);
                    }
                }
            }

            options.OrderActionsBy(o => o.ActionDescriptor.DisplayName);

            var scheme = new OpenApiSecurityScheme()
            {
                Description = "Authorization header. \r\nExample: 'Bearer yswenli'",
                Scheme = "oauth2",
                Name = "Authorization",
                In = ParameterLocation.Header,
                Type = SecuritySchemeType.ApiKey
            };
            options.AddSecurityDefinition("Authorization", scheme);
            options.AddSecurityRequirement(doc => new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference("Authorization", doc)] = []
            });

            options.DocInclusionPredicate((docName, apiDescription) =>
            {
                var template = apiDescription.ActionDescriptor.AttributeRouteInfo?.Template ?? string.Empty;
                switch (docName)
                {
                    case "admin":
                        return template.IsNotNullOrEmpty() && template.StartsWith("api/admin/");
                    case "mobile":
                        return template.IsNotNullOrEmpty() && template.StartsWith("api/mobile/");
                    case "internal":
                        return template.IsNotNullOrEmpty() && template.StartsWith("api/internal/");
                    case "open":
                        return template.IsNotNullOrEmpty() && template.StartsWith("api/open/");
                    case "default":
                    default:
                        if (template.IsNullOrEmpty()) return true;
                        else
                        {
                            if (!template.StartsWith("api/admin/")
                            && !template.StartsWith("api/mobile/")
                            && !template.StartsWith("api/internal/")
                            && !template.StartsWith("api/open/"))
                            {
                                return true;
                            }
                        }
                        return false;
                }
            });

            options.CustomSchemaIds(type => type.FullName);

            options.DocumentFilter<SwaggerApiFilter>();
            options.DocumentFilter<SwaggerLowerCaseFilter>();
            options.OperationFilter<SwaggerFileUploadFilter>();
            options.OperationFilter<SwaggerSafeComparisonFilter>();
            options.OperationFilter<SwaggerJwtFilter>();
            options.OperationFilter<SwaggerDisplayNameFilter>();

            options.CustomOperationIds(apiDesc =>
            {
                var ca = apiDesc.ActionDescriptor as ControllerActionDescriptor;
                if (ca != null)
                {
                    foreach (var meta in ca.EndpointMetadata)
                    {
                        if (meta is HttpMethodMetadata methodMeta)
                        {
                            return $"{ca.ControllerName}_{ca.ActionName}_{string.Join(",", methodMeta.HttpMethods)}";
                        }
                    }

                    return $"{ca.ControllerName}_{ca.ActionName}";
                }

                return "";
            });
        });

        //用于swagger MarkDown生成
        services.AddSwaggerMarkdownDoc();
    }
}
