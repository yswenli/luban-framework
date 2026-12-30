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
*修改时间：2026/12/30 18:30:00
*修改人： yswenli
*版本号： v2026.12.29.2
*描述：迁移到 SAEA.Mvc 宿主、过滤器、结果与认证适配
*
*****************************************************************************/
using System.IO.Compression;
using System.Reflection;

using Microsoft.OpenApi;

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
    /// Swagger中间件实现：输出 JSON、UI 页面与内嵌静态资源
    /// </summary>
    private static class SwaggerMiddleware
    {
        private const string UiAssemblyName = "Swashbuckle.AspNetCore.SwaggerUI";
        private const string UiResourcePrefix = "Swashbuckle.AspNetCore.SwaggerUI.node_modules.swagger_ui_dist.";

        private static readonly Dictionary<string, string> AssetContentTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            [".js"] = "application/javascript; charset=utf-8",
            [".css"] = "text/css; charset=utf-8",
            [".png"] = "image/png",
            [".html"] = "text/html; charset=utf-8"
        };

        private static readonly HashSet<string> UiAssets = new(StringComparer.OrdinalIgnoreCase)
        {
            "swagger-ui.css",
            "swagger-ui-bundle.js",
            "swagger-ui-standalone-preset.js",
            "swagger-ui.js",
            "index.css",
            "index.js",
            "favicon-16x16.png",
            "favicon-32x32.png",
            "oauth2-redirect.html",
            "oauth2-redirect.js",
            "absolute-path.js",
            "swagger-initializer.js"
        };

        /// <summary>
        /// 尝试处理 Swagger 相关请求
        /// </summary>
        /// <param name="context">当前请求上下文</param>
        /// <returns>已接管返回 true</returns>
        public static async Task<bool> TryHandleAsync(SAEA.MVC.Hosting.HttpContext context)
        {
            var path = LuBan.Web.SaeaAdapter.SaeaContext.GetRequestPath(context);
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

            if (segments.Length == 1)
            {
                var assetName = segments[0];
                if (UiAssets.Contains(assetName))
                {
                    var bytes = ReadUiAsset(assetName);
                    if (bytes != null)
                    {
                        await WriteBytesAsync(context, bytes, GetContentType(assetName));
                        return true;
                    }
                }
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
                var generator = context.RequestServices?.GetService<SwaggerGenerator>();
                if (generator == null)
                {
                    await WriteTextAsync(context, "SwaggerGenerator 未注册", "text/plain; charset=utf-8", 500);
                    return;
                }

                var document = generator.GetSwagger(group);
                if (document == null)
                {
                    await WriteTextAsync(context, "Unknown swagger document: " + group, "text/plain; charset=utf-8", 404);
                    return;
                }

                // 保持旧 UseSwagger PreSerializeFilters 的前缀服务器行为
                var prefix = LuBan.Web.SaeaAdapter.SaeaContext.GetHeader(context, "X-Forwarded-Prefix") ?? string.Empty;
                document.Servers ??= new List<OpenApiServer>();
                document.Servers.Clear();
                document.Servers.Add(new OpenApiServer { Url = "/" + prefix.Trim('/') });

                using var writer = new StringWriter();
                var jsonWriter = new OpenApiJsonWriter(writer);
                document.SerializeAsV3(jsonWriter);
                await WriteTextAsync(context, writer.ToString(), "application/json; charset=utf-8");
            }
            catch (Swashbuckle.AspNetCore.Swagger.UnknownSwaggerDocument)
            {
                await WriteTextAsync(context, "Unknown swagger document: " + group, "text/plain; charset=utf-8", 404);
            }
            catch (Exception ex)
            {
                Logger.Warn("Swagger 文档生成失败", ex);
                await WriteTextAsync(context, "Swagger 文档生成失败: " + ex.Message, "text/plain; charset=utf-8", 500);
            }
        }

        /// <summary>
        /// 生成 Swagger UI 页面
        /// </summary>
        /// <returns>HTML 文本</returns>
        private static string BuildIndexHtml()
        {
            var groups = SwaggerGroupInfo.Default.Values.ToList();
            var urls = string.Join(", ", groups.Select(g =>
                $"{{ url: \"/swagger/{g.GroupName}/swagger.json\", name: \"{EscapeJs(g.Title)}\" }}"));
            var primaryName = groups.Count > 0 ? EscapeJs(groups[0].Title) : string.Empty;

            return "<!DOCTYPE html>\n" +
                   "<html lang=\"zh-CN\">\n" +
                   "<head>\n" +
                   "    <meta charset=\"UTF-8\">\n" +
                   "    <title>http-api-文档</title>\n" +
                   "    <link rel=\"stylesheet\" type=\"text/css\" href=\"/swagger/swagger-ui.css\">\n" +
                   "    <link rel=\"stylesheet\" type=\"text/css\" href=\"/swagger/index.css\">\n" +
                   "    <link rel=\"icon\" type=\"image/png\" href=\"/swagger/favicon-32x32.png\" sizes=\"32x32\" />\n" +
                   "    <link rel=\"icon\" type=\"image/png\" href=\"/swagger/favicon-16x16.png\" sizes=\"16x16\" />\n" +
                   "</head>\n" +
                   "<body>\n" +
                   "    <div id=\"swagger-ui\"></div>\n" +
                   "    <script src=\"/swagger/swagger-ui-bundle.js\" charset=\"utf-8\"></script>\n" +
                   "    <script src=\"/swagger/swagger-ui-standalone-preset.js\" charset=\"utf-8\"></script>\n" +
                   "    <script src=\"/swagger/zh_CN.js\" charset=\"utf-8\"></script>\n" +
                   "    <script>\n" +
                   "        window.onload = function () {\n" +
                   "            const ui = SwaggerUIBundle({\n" +
                   $"                urls: [{urls}],\n" +
                   $"                urls.primaryName: \"{primaryName}\",\n" +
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
        /// 转义 JS 字符串内容
        /// </summary>
        private static string EscapeJs(string value)
        {
            return (value ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", string.Empty).Replace("\n", string.Empty);
        }

        /// <summary>
        /// 从 Swashbuckle UI 程序集读取内嵌静态资源，自动解压 gzip 资源
        /// </summary>
        /// <param name="assetName">资源文件名</param>
        /// <returns>资源字节；不存在时返回 null</returns>
        private static byte[]? ReadUiAsset(string assetName)
        {
            var assembly = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == UiAssemblyName)
                ?? Assembly.Load(UiAssemblyName);
            var resourceName = UiResourcePrefix + assetName;
            using var stream = assembly.GetManifestResourceStream(resourceName);
            if (stream == null) return null;

            using var memory = new MemoryStream();
            stream.CopyTo(memory);
            var bytes = memory.ToArray();
            if (bytes.Length >= 2 && bytes[0] == 0x1F && bytes[1] == 0x8B)
            {
                using var compressed = new MemoryStream(bytes);
                using var gzip = new GZipStream(compressed, CompressionMode.Decompress);
                using var decompressed = new MemoryStream();
                gzip.CopyTo(decompressed);
                return decompressed.ToArray();
            }
            return bytes;
        }

        /// <summary>
        /// 根据扩展名获取内容类型
        /// </summary>
        private static string GetContentType(string fileName)
        {
            var extension = Path.GetExtension(fileName);
            return AssetContentTypes.TryGetValue(extension, out var contentType) ? contentType : "application/octet-stream";
        }

        /// <summary>
        /// 输出文本响应
        /// </summary>
        private static Task WriteTextAsync(SAEA.MVC.Hosting.HttpContext context, string text, string contentType, int statusCode = 200)
        {
            return LuBan.Web.SaeaAdapter.SaeaContext.WriteResponseAsync(context, text, encoding: Encoding.UTF8, statusCode: statusCode, contentType: contentType);
        }

        /// <summary>
        /// 输出二进制响应
        /// </summary>
        private static async Task WriteBytesAsync(SAEA.MVC.Hosting.HttpContext context, byte[] bytes, string contentType)
        {
            context.Response.Status = HttpStatusCode.OK;
            context.Response.ContentType = contentType;
            var body = context.ResponseBody;
            if (bytes.Length > 0)
                await body.WriteAsync(bytes, 0, bytes.Length);
            await body.FlushAsync();
        }
    }
}
