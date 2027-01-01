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
*修改时间：2026/12/31 16:00:00
*修改人： yswenli
*版本号： v2026.12.29.2
*描述：OpenAPI 文档生成切换为 SAEA.MVC 原生生成器，移除 Swashbuckle 依赖与宿主环境适配
*
*****************************************************************************/
namespace LuBan.Web.Core.Swagger;

#nullable disable warnings

/// <summary>
/// Swagger Doc配置
/// </summary>
public static class SwaggerConfigureService
{
    /// <summary>
    /// 当前由 ServiceHost 创建的 SAEA MVC 应用实例，供 OpenAPI 文档生成读取控制器与路由元数据
    /// </summary>
    internal static SAEAMvcApplication Application { get; set; }

    /// <summary>
    /// 按分组缓存 OpenAPI 生成选项，避免每次请求重复扫描程序集与 XML 注释
    /// </summary>
    static readonly ConcurrentDictionary<string, OpenApiGenerationOptions> _optionsCache = new(StringComparer.Ordinal);

    /// <summary>
    /// 注册 swagger 配置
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

        var xmlComments = LoadXmlComments();
        foreach (var item in SwaggerGroupInfo.Default.Values)
        {
            _optionsCache[item.GroupName] = BuildOptions(item, hostingOptions, xmlComments);
        }

        //用于swagger MarkDown生成
        services.AddSwaggerMarkdownDoc();
    }

    /// <summary>
    /// 按分组生成 OpenAPI 文档，供 Swagger 中间件与 Markdown/JS SDK 生成器调用
    /// </summary>
    /// <param name="groupName">分组名称，需存在于 <see cref="SwaggerGroupInfo.Default"/></param>
    /// <returns>生成的 OpenAPI 文档；应用未就绪或分组未知时返回 null</returns>
    internal static OpenApiDocument GenerateDocument(string groupName)
    {
        if (Application == null) return null;
        if (string.IsNullOrEmpty(groupName)) return null;

        var groups = SwaggerGroupInfo.Default;
        if (!groups.TryGetValue(groupName, out var groupInfo)) return null;

        if (!_optionsCache.TryGetValue(groupName, out var options))
        {
            options = BuildOptions(groupInfo, HostingOptions.Default, LoadXmlComments());
            _optionsCache[groupName] = options;
        }

        var descriptions = ApiMetadataProvider.GetApiDescriptions(Application);
        var filtered = FilterDescriptions(descriptions, groupName);
        return new SaeaOpenApiGenerator().Generate(filtered, options);
    }

    /// <summary>
    /// 构建单个分组的 OpenAPI 生成选项
    /// </summary>
    /// <param name="groupInfo">分组配置</param>
    /// <param name="hostingOptions">宿主配置</param>
    /// <param name="xmlComments">XML 注释提供器</param>
    /// <returns>生成选项</returns>
    internal static OpenApiGenerationOptions BuildOptions(SwaggerGroupInfo groupInfo, HostingOptions hostingOptions, XmlCommentsProvider xmlComments)
    {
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

        return new OpenApiGenerationOptions
        {
            Title = groupInfo.Title,
            Version = groupInfo.Version,
            Description = $"{ConfigUtil.GetServiceName()} ，点击<a href='{sdkUrl}{groupInfo.GroupName}' target='_blank'>这里</a>下载{groupInfo.Title} js sdk",
            ContactName = "Contact",
            ContactEmail = "yswenli@outlook.com",
            ContactUrl = "https://yswenli.cnblogs.com/",
            LicenseName = $"⬇️下载 {groupInfo.Title}文档",
            LicenseUrl = docUrl + groupInfo.GroupName,
            Servers = new List<OpenApiServer>
            {
                new OpenApiServer
                {
                    Url = hostingOptions.Domain,
                    Description = "配置的域名地址"
                }
            },
            SecuritySchemeName = "Authorization",
            SecurityScheme = new OpenApiSecurityScheme
            {
                Description = "Authorization header. \r\nExample: 'Bearer yswenli'",
                Scheme = "oauth2",
                Name = "Authorization",
                In = ParameterLocation.Header,
                Type = SecuritySchemeType.ApiKey
            },
            XmlComments = xmlComments,
            LowercasePaths = true,
            OperationFilters = new List<IOpenApiOperationFilter>
            {
                new SwaggerFileUploadFilter(),
                new SwaggerSafeComparisonFilter(),
                new SwaggerJwtFilter(),
                new SwaggerDisplayNameFilter()
            }
        };
    }

    /// <summary>
    /// 扫描已加载程序集并按旧规则加载同名 XML 注释文件
    /// </summary>
    /// <returns>XML 注释提供器</returns>
    static XmlCommentsProvider LoadXmlComments()
    {
        var provider = XmlCommentsProvider.Load(Array.Empty<string>());

        var currentAssemblies = AppDomain.CurrentDomain.GetAssemblies()
            .Where(a => !string.IsNullOrEmpty(a.FullName))
            .Where(a =>
                a.FullName.StartsWith("WebApplication1") ||
                a.FullName.StartsWith("LuBanFramework") ||
                a.FullName.StartsWith("System"))
            .Distinct();

        foreach (var assembly in currentAssemblies)
        {
            try
            {
                var location = string.IsNullOrEmpty(assembly.Location) ? null : assembly.Location;
                if (location != null)
                {
                    var xmlPath = location.Replace(".dll", ".xml").Replace(".exe", ".xml");
                    if (FileUtil.Exists(xmlPath))
                    {
                        provider.AddXmlFile(xmlPath);
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Warn("swagger加载xml失败", ex);
            }
        }

        return provider;
    }

    /// <summary>
    /// 按分组与隐藏/显示特性过滤 API 描述
    /// </summary>
    /// <param name="descriptions">API 描述集合</param>
    /// <param name="groupName">分组名称</param>
    /// <returns>过滤后的描述列表</returns>
    internal static List<ApiDescription> FilterDescriptions(IEnumerable<ApiDescription> descriptions, string groupName)
    {
        var result = new List<ApiDescription>();
        if (descriptions == null) return result;

        foreach (var description in descriptions)
        {
            if (description == null) continue;
            if (IsHidden(description)) continue;
            if (!MatchGroup(groupName, description.RouteTemplate)) continue;
            result.Add(description);
        }

        return result;
    }

    /// <summary>
    /// 判断描述对应的 action 或控制器是否在文档中隐藏（SwaggerShow 优先放行）
    /// </summary>
    /// <param name="description">API 描述</param>
    /// <returns>隐藏返回 true</returns>
    internal static bool IsHidden(ApiDescription description)
    {
        if (description == null) return true;

        var method = description.ActionMethod;
        var controllerType = description.ControllerType;

        if (HasAttribute<SwaggerShowAttribute>(method) || HasAttribute<SwaggerShowAttribute>(controllerType))
        {
            return false;
        }

        return HasAttribute<SwaggerHiddenAttribute>(method) || HasAttribute<SwaggerHiddenAttribute>(controllerType);
    }

    /// <summary>
    /// 判断成员是否声明了指定特性
    /// </summary>
    /// <typeparam name="TAttribute">特性类型</typeparam>
    /// <param name="member">方法或类型，可为 null</param>
    /// <returns>存在返回 true</returns>
    static bool HasAttribute<TAttribute>(MemberInfo member) where TAttribute : Attribute
    {
        if (member == null) return false;
        return member.GetCustomAttributesData().Any(t => t.AttributeType == typeof(TAttribute));
    }

    /// <summary>
    /// 判断路由模板是否归属指定分组，规则与旧 DocInclusionPredicate 一致
    /// </summary>
    /// <param name="groupName">分组名称</param>
    /// <param name="routeTemplate">含前导斜杠的路由模板</param>
    /// <returns>匹配返回 true</returns>
    internal static bool MatchGroup(string groupName, string routeTemplate)
    {
        var template = routeTemplate ?? string.Empty;
        while (template.StartsWith("/", StringComparison.Ordinal))
        {
            template = template.Substring(1);
        }

        switch (groupName)
        {
            case "admin":
                return template.StartsWith("api/admin/", StringComparison.Ordinal);
            case "mobile":
                return template.StartsWith("api/mobile/", StringComparison.Ordinal);
            case "internal":
                return template.StartsWith("api/internal/", StringComparison.Ordinal);
            case "open":
                return template.StartsWith("api/open/", StringComparison.Ordinal);
            case "default":
            default:
                if (template.IsNullOrEmpty()) return true;
                return !template.StartsWith("api/admin/", StringComparison.Ordinal)
                    && !template.StartsWith("api/mobile/", StringComparison.Ordinal)
                    && !template.StartsWith("api/internal/", StringComparison.Ordinal)
                    && !template.StartsWith("api/open/", StringComparison.Ordinal);
        }
    }
}
