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
*文件名： SwaggerMiddlewareExtentions
*版本号： V1.0.0.0
*唯一标识：058a760a-cf4b-4bdf-a8c6-101c23d7a0de
*当前的用户域：yswenli
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2021/4/23 13:37:38
*描述：swagger配置相关中间件
*
*=====================================================================
*修改标记
*修改时间：2026/12/31 16:00:00
*修改人： yswenli
*版本号： v2026.12.29.2
*描述：Swagger UI 静态资源改引 CDN，文档改由 SAEA.MVC 原生生成器输出
*
*****************************************************************************/
namespace LuBan.Web.Core.Swagger;

/// <summary>
/// swagger配置相关中间件
/// </summary>
public static class SwaggerMiddlewareExtentions
{
    /// <summary>
    /// 自定义swagger ui界面
    /// </summary>
    /// <param name="app"></param>
    /// <param name="hostingOptions"></param>
    public static SAEAMvcApplication UseCustomerSwaggerUI(this SAEAMvcApplication app, HostingOptions hostingOptions)
    {
        if (hostingOptions.AppOptions.DisableSwagger)
        {
            return app;
        }

        SwaggerConfigureService.Application = app;

        app.Use(async (context, next) =>
        {
            if (await SwaggerMiddleware.TryHandleAsync(context))
                return;
            await next();
        });

        return app;
    }

    /// <summary>
    /// Swagger中间件实现：输出 JSON 与 UI 页面，静态资源引用 CDN
    /// </summary>
    internal static class SwaggerMiddleware
    {
        /// <summary>
        /// 默认 Swagger UI 静态资源 CDN 基址
        /// </summary>
        internal const string DefaultAssetsBaseUrl = "https://cdn.jsdelivr.net/npm/swagger-ui-dist@5.29.5";

        /// <summary>
        /// 尝试处理 Swagger 相关请求
        /// </summary>
        /// <param name="context">当前请求上下文</param>
        /// <returns>已接管返回 true</returns>
        public static async Task<bool> TryHandleAsync(SAEA.MVC.Hosting.HttpContext context)
        {
            var path = SaeaContext.GetRequestPath(context);
            if (path != "/swagger" && !path.StartsWith("/swagger/", StringComparison.OrdinalIgnoreCase))
                return false;

            if (string.Equals(path, "/swagger", StringComparison.OrdinalIgnoreCase)
                || string.Equals(path, "/swagger/", StringComparison.OrdinalIgnoreCase)
                || string.Equals(path, "/swagger/index.html", StringComparison.OrdinalIgnoreCase))
            {
                await WriteTextAsync(context, BuildIndexHtml(), "text/html; charset=utf-8");
                return true;
            }

            var remainder = path.Substring("/swagger/".Length);
            if (string.Equals(remainder, "zh_CN.js", StringComparison.OrdinalIgnoreCase))
            {
                await WriteTextAsync(context, "// Swagger UI 中文脚本占位（原 /swagger/zh_CN.js 资源未随仓库提供）\r\n", "application/javascript; charset=utf-8");
                return true;
            }

            var segments = remainder.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length == 2 && string.Equals(segments[1], "swagger.json", StringComparison.OrdinalIgnoreCase))
            {
                var group = string.Equals(segments[0], "v1", StringComparison.OrdinalIgnoreCase) ? "default" : segments[0];
                await WriteSwaggerJsonAsync(context, group);
                return true;
            }

            await WriteTextAsync(context, "404 Not Found", "text/plain; charset=utf-8", 404);
            return true;
        }

        /// <summary>
        /// 生成 Swagger JSON 响应
        /// </summary>
        /// <param name="context">当前请求上下文</param>
        /// <param name="group">文档分组</param>
        private static async Task WriteSwaggerJsonAsync(SAEA.MVC.Hosting.HttpContext context, string group)
        {
            try
            {
                var document = SwaggerConfigureService.GenerateDocument(group);
                if (document == null)
                {
                    await WriteTextAsync(context, "Unknown swagger document: " + group, "text/plain; charset=utf-8", 404);
                    return;
                }

                // 保持旧 UseSwagger PreSerializeFilters 的前缀服务器行为
                var prefix = SaeaContext.GetHeader(context, "X-Forwarded-Prefix") ?? string.Empty;
                document.Servers ??= new List<OpenApiServer>();
                document.Servers.Clear();
                document.Servers.Add(new OpenApiServer { Url = "/" + prefix.Trim('/') });

                using var writer = new StringWriter();
                var jsonWriter = new OpenApiJsonWriter(writer);
                document.SerializeAsV3(jsonWriter);
                await WriteTextAsync(context, writer.ToString(), "application/json; charset=utf-8");
            }
            catch (Exception ex)
            {
                Logger.Error($"Swagger 文档生成失败, group:{group}", ex);
                await WriteTextAsync(context, "Swagger 文档生成失败", "text/plain; charset=utf-8", 500);
            }
        }

        /// <summary>
        /// 解析 Swagger UI 静态资源基址，未配置时回退到默认 CDN 地址
        /// </summary>
        /// <returns>静态资源基址，末尾不带斜杠</returns>
        internal static string ResolveAssetsBaseUrl()
        {
            string? configured = null;
            try
            {
                configured = HostingOptions.Default?.AppOptions?.SwaggerUiAssetsBaseUrl;
            }
            catch (Exception)
            {
                configured = null;
            }
            return string.IsNullOrWhiteSpace(configured) ? DefaultAssetsBaseUrl : configured.Trim().TrimEnd('/');
        }

        /// <summary>
        /// 生成 Swagger UI 页面
        /// </summary>
        /// <returns>HTML 文本</returns>
        internal static string BuildIndexHtml()
        {
            return BuildIndexHtml(ResolveAssetsBaseUrl());
        }

        /// <summary>
        /// 按指定静态资源基址生成 Swagger UI 页面
        /// </summary>
        /// <param name="assetsBaseUrl">静态资源基址，为空时使用默认 CDN 地址</param>
        /// <returns>HTML 文本</returns>
        internal static string BuildIndexHtml(string assetsBaseUrl)
        {
            var baseUrl = string.IsNullOrWhiteSpace(assetsBaseUrl) ? DefaultAssetsBaseUrl : assetsBaseUrl.Trim().TrimEnd('/');
            var assetBase = WebUtility.HtmlEncode(baseUrl);
            var groups = SwaggerGroupInfo.Default.Values.ToList();
            // 分组名与标题统一经 JSON 序列化为合法 JS 字符串字面量，避免引号、反斜杠或换行破坏内联脚本
            var urls = string.Join(", ", groups.Select(g =>
                $"{{ url: {JsonSerializer.Serialize("/swagger/" + g.GroupName + "/swagger.json")}, name: {JsonSerializer.Serialize(g.Title ?? string.Empty)} }}"));
            var primaryName = JsonSerializer.Serialize(groups.Count > 0 ? groups[0].Title ?? string.Empty : string.Empty);

            return "<!DOCTYPE html>\n" +
                   "<html lang=\"zh-CN\">\n" +
                   "<head>\n" +
                   "    <meta charset=\"UTF-8\">\n" +
                   "    <title>http-api-文档</title>\n" +
                   $"    <link rel=\"stylesheet\" type=\"text/css\" href=\"{assetBase}/swagger-ui.css\">\n" +
                   $"    <link rel=\"icon\" type=\"image/png\" href=\"{assetBase}/favicon-32x32.png\" sizes=\"32x32\" />\n" +
                   $"    <link rel=\"icon\" type=\"image/png\" href=\"{assetBase}/favicon-16x16.png\" sizes=\"16x16\" />\n" +
                   "</head>\n" +
                   "<body>\n" +
                   "    <div id=\"swagger-ui\"></div>\n" +
                   $"    <script src=\"{assetBase}/swagger-ui-bundle.js\" charset=\"utf-8\"></script>\n" +
                   $"    <script src=\"{assetBase}/swagger-ui-standalone-preset.js\" charset=\"utf-8\"></script>\n" +
                   "    <script src=\"/swagger/zh_CN.js\" charset=\"utf-8\"></script>\n" +
                   "    <script>\n" +
                   "        window.onload = function () {\n" +
                   "            const ui = SwaggerUIBundle({\n" +
                   $"                urls: [{urls}],\n" +
                   $"                \"urls.primaryName\": {primaryName},\n" +
                   "                dom_id: \"#swagger-ui\",\n" +
                   "                presets: [SwaggerUIBundle.presets.apis, SwaggerUIStandalonePreset],\n" +
                   "                layout: \"StandaloneLayout\",\n" +
                   "                deepLinking: true,\n" +
                   "                displayRequestDuration: true,\n" +
                   "                docExpansion: \"list\",\n" +
                   "                defaultModelRendering: \"example\",\n" +
                   "                defaultModelExpandDepth: 1,\n" +
                   "                defaultModelsExpandDepth: -1\n" +
                   "            });\n" +
                   "            ui.initOAuth({});\n" +
                   "            window.ui = ui;\n" +
                   "        };\n" +
                   "    </script>\n" +
                   "</body>\n" +
                   "</html>";
        }

        /// <summary>
        /// 输出文本响应
        /// </summary>
        private static Task WriteTextAsync(SAEA.MVC.Hosting.HttpContext context, string text, string contentType, int statusCode = 200)
        {
            return SaeaContext.WriteResponseAsync(context, text, encoding: Encoding.UTF8, statusCode: statusCode, contentType: contentType);
        }
    }
}
