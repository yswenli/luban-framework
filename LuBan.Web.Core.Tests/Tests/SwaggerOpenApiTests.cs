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
*命名空间：LuBan.Web.Core.Tests
*文件名： SwaggerOpenApiTests
*版本号： v2026.12.29.2
*唯一标识：5f1a7c2e-9b3d-4e6f-8a01-c2d4e6f8a0b2
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/12/31 16:00:00
*描述：Swagger UI CDN 资源与 OpenAPI 分组过滤规则的回归用例
*
*=================================================
*修改标记
*修改时间：2026/12/31 16:00:00
*修改人： yswenli
*版本号： v2026.12.29.2
*描述：新增，覆盖 CDN 资源基址与分组匹配规则
*
*****************************************************************************/
using LuBan.Web.Core.Swagger;

namespace LuBan.Web.Core.Tests;

/// <summary>
/// Swagger UI CDN 资源与 OpenAPI 分组过滤规则的回归用例。
/// </summary>
[TestClass]
public class SwaggerOpenApiTests
{
    /// <summary>
    /// 默认 UI 页面应引用 jsDelivr 上的 swagger-ui-dist 资源，本地仅保留 zh_CN.js 占位脚本。
    /// </summary>
    [TestMethod]
    public void BuildIndexHtml_Default_ReferencesCdnAssets()
    {
        var html = SwaggerMiddlewareExtentions.SwaggerMiddleware.BuildIndexHtml();

        StringAssert.Contains(html, "https://cdn.jsdelivr.net/npm/swagger-ui-dist@5.29.5/swagger-ui.css");
        StringAssert.Contains(html, "https://cdn.jsdelivr.net/npm/swagger-ui-dist@5.29.5/swagger-ui-bundle.js");
        StringAssert.Contains(html, "https://cdn.jsdelivr.net/npm/swagger-ui-dist@5.29.5/swagger-ui-standalone-preset.js");
        StringAssert.Contains(html, "https://cdn.jsdelivr.net/npm/swagger-ui-dist@5.29.5/favicon-32x32.png");
        StringAssert.Contains(html, "https://cdn.jsdelivr.net/npm/swagger-ui-dist@5.29.5/favicon-16x16.png");
        StringAssert.Contains(html, "src=\"/swagger/zh_CN.js\"");
        Assert.IsFalse(html.Contains("/swagger/index.css", StringComparison.Ordinal), "不再引用已移除的本地 index.css");
        Assert.IsFalse(html.Contains("/swagger/swagger-ui-bundle.js", StringComparison.Ordinal), "不再从本地提供 swagger-ui-bundle.js");
    }

    /// <summary>
    /// 自定义资源基址应生效并去掉末尾斜杠，避免拼接出双斜杠地址。
    /// </summary>
    [TestMethod]
    public void BuildIndexHtml_CustomBaseUrl_UsesMirrorWithoutDoubleSlash()
    {
        var html = SwaggerMiddlewareExtentions.SwaggerMiddleware.BuildIndexHtml("https://mirror.example.com/swagger-ui/");

        StringAssert.Contains(html, "https://mirror.example.com/swagger-ui/swagger-ui.css");
        StringAssert.Contains(html, "https://mirror.example.com/swagger-ui/swagger-ui-bundle.js");
        Assert.IsFalse(html.Contains("mirror.example.com/swagger-ui//", StringComparison.Ordinal), "基址末尾斜杠应被去除");
        Assert.IsFalse(html.Contains("cdn.jsdelivr.net", StringComparison.Ordinal), "自定义基址时不应再出现默认 CDN 地址");
    }

    /// <summary>
    /// 分组匹配规则应与旧 DocInclusionPredicate 一致：四个前缀分组各取对应前缀，default 取其余。
    /// </summary>
    [TestMethod]
    public void MatchGroup_FollowsRoutePrefixRules()
    {
        Assert.IsTrue(SwaggerConfigureService.MatchGroup("admin", "/api/admin/user/list"));
        Assert.IsTrue(SwaggerConfigureService.MatchGroup("mobile", "/api/mobile/auth/login"));
        Assert.IsTrue(SwaggerConfigureService.MatchGroup("internal", "/api/internal/health/ping"));
        Assert.IsTrue(SwaggerConfigureService.MatchGroup("open", "/api/open/auth/login"));

        Assert.IsFalse(SwaggerConfigureService.MatchGroup("admin", "/api/mobile/auth/login"));
        Assert.IsFalse(SwaggerConfigureService.MatchGroup("mobile", "/api/admin/user/list"));
        Assert.IsFalse(SwaggerConfigureService.MatchGroup("open", "/api/internal/health/ping"));

        Assert.IsTrue(SwaggerConfigureService.MatchGroup("default", "/api/home/hello"));
        Assert.IsTrue(SwaggerConfigureService.MatchGroup("default", "/"));
        Assert.IsFalse(SwaggerConfigureService.MatchGroup("default", "/api/admin/user/list"));
        Assert.IsFalse(SwaggerConfigureService.MatchGroup("default", "/api/mobile/auth/login"));
        Assert.IsFalse(SwaggerConfigureService.MatchGroup("default", "/api/internal/health/ping"));
        Assert.IsFalse(SwaggerConfigureService.MatchGroup("default", "/api/open/auth/login"));
    }
}
