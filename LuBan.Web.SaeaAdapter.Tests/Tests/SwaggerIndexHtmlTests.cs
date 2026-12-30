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
*公司名称：Walle
*命名空间：LuBan.Web.SaeaAdapter.Tests
*文件名： SwaggerIndexHtmlTests
*版本号： V1.0.0.0
*唯一标识：cf8f4e0c-4f56-4f0f-9b38-0e8a0f4a9d2b
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/12/31 10:00:00
*描述：Swagger UI 页面脚本与 HTTPS 监听配置解析的回归用例
*
*=================================================
*修改标记
*修改时间：2026/12/31 10:00:00
*修改人： yswenli
*版本号： V1.0.0.0
*描述：新增，覆盖带点对象键引号修复、证书配置解析与 http/https 混配校验
*
*****************************************************************************/
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using LuBan.Web.Core;
using LuBan.Web.Core.Swagger;
using Microsoft.Extensions.Configuration;

namespace LuBan.Web.SaeaAdapter.Tests;

/// <summary>
/// Swagger UI 页面脚本与 HTTPS 监听配置解析的回归用例。
/// </summary>
[TestClass]
public class SwaggerIndexHtmlTests
{
    /// <summary>
    /// Swagger UI 内联脚本中的 urls.primaryName 必须写成带引号的合法 JS 对象键。
    /// </summary>
    [TestMethod]
    public void BuildIndexHtml_DottedPrimaryNameKey_IsQuotedJsProperty()
    {
        var html = SwaggerMiddlewareExtentions.SwaggerMiddleware.BuildIndexHtml();

        StringAssert.Contains(html, "\"urls.primaryName\":", "带点的配置键必须加引号，否则浏览器会报 SyntaxError");
        Assert.IsFalse(html.Contains("                urls.primaryName:", StringComparison.Ordinal), "不得再输出未加引号的 urls.primaryName 键");
        StringAssert.Contains(html, "url: \"/swagger/default/swagger.json\"", "分组地址应为合法 JS 字符串字面量");
    }

    /// <summary>
    /// 同时配置 http:// 与 https:// 监听地址时应直接报错，避免 TLS 配置作用到全部端口。
    /// </summary>
    [TestMethod]
    public void EnsureConsistentSchemes_MixedHttpAndHttps_ThrowsNotSupported()
    {
        var urls = new[] { "http://127.0.0.1:5000", "https://127.0.0.1:5001" };

        try
        {
            HttpsCertificateResolver.EnsureConsistentSchemes(urls);
            Assert.Fail("http 与 https 混配应抛出 NotSupportedException");
        }
        catch (NotSupportedException)
        {
        }
    }

    /// <summary>
    /// 仅 https:// 地址时应识别为需要启用 TLS。
    /// </summary>
    [TestMethod]
    public void ContainsHttps_HttpsUrl_ReturnsTrue()
    {
        Assert.IsTrue(HttpsCertificateResolver.ContainsHttps(new[] { "http://127.0.0.1:5000", "HTTPS://localhost:5001" }), "存在 https:// 地址时应返回 true");
        Assert.IsFalse(HttpsCertificateResolver.ContainsHttps(new[] { "http://127.0.0.1:5000" }), "纯 http 地址不应启用 TLS");
    }

    /// <summary>
    /// 配置 Kestrel 默认证书路径（相对内容根）与口令时应加载到带私钥的服务器证书。
    /// </summary>
    [TestMethod]
    public void Resolve_ConfiguredRelativePfx_LoadsCertificateWithPrivateKey()
    {
        var directory = Path.Combine(Path.GetTempPath(), "luban-https-resolver-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);

        try
        {
            using var rsa = RSA.Create(2048);
            var request = new CertificateRequest("CN=localhost", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            using var generated = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
            File.WriteAllBytes(Path.Combine(directory, "server.pfx"), generated.Export(X509ContentType.Pfx, "pfx-password"));

            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    [HttpsCertificateResolver.CertificatePathKey] = "server.pfx",
                    [HttpsCertificateResolver.CertificatePasswordKey] = "pfx-password"
                })
                .Build();

            using var certificate = HttpsCertificateResolver.Resolve(configuration, directory);

            Assert.IsTrue(certificate.HasPrivateKey, "加载的证书应包含私钥");
            Assert.AreEqual("localhost", certificate.GetNameInfo(X509NameType.SimpleName, false), true, "证书主题应为 localhost");
        }
        finally
        {
            try { Directory.Delete(directory, true); } catch { }
        }
    }

    /// <summary>
    /// 配置了不存在的证书路径时应抛出包含配置键的清晰异常，且不回退开发证书。
    /// </summary>
    [TestMethod]
    public void Resolve_MissingConfiguredPfx_ThrowsClearInvalidOperation()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [HttpsCertificateResolver.CertificatePathKey] = "missing-server.pfx"
            })
            .Build();

        try
        {
            HttpsCertificateResolver.Resolve(configuration, Path.GetTempPath());
            Assert.Fail("证书文件缺失应抛出 InvalidOperationException");
        }
        catch (InvalidOperationException exception)
        {
            StringAssert.Contains(exception.Message, HttpsCertificateResolver.CertificatePathKey, "异常信息应指出出错的配置键");
        }
    }
}
