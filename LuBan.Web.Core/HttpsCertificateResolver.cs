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
*命名空间：LuBan.Web.Core
*文件名： HttpsCertificateResolver
*版本号： V1.0.0.0
*唯一标识：6f3f0a71-7d8e-4d2f-9d27-2c1b1f4a9e53
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/12/31 10:00:00
*描述：解析 https:// 监听所需 TLS 证书并校验监听协议一致性
*
*=================================================
*修改标记
*修改时间：2026/12/31 10:00:00
*修改人： yswenli
*版本号： v2026.12.29.2
*描述：新增，优先读取 Kestrel 默认证书配置，其次回退当前用户本地主机开发证书
*
*****************************************************************************/
using SAEA.Sockets.Ssl;

using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace LuBan.Web.Core;

/// <summary>
/// 解析 https:// 监听所需 TLS 证书并校验监听协议一致性
/// </summary>
internal static class HttpsCertificateResolver
{
    internal const string CertificatePathKey = "Kestrel:Certificates:Default:Path";
    internal const string CertificatePasswordKey = "Kestrel:Certificates:Default:Password";

    /// <summary>
    /// 判断监听地址列表是否包含 https:// 地址
    /// </summary>
    /// <param name="urls">监听地址列表</param>
    /// <returns>存在 https:// 地址时返回 true</returns>
    internal static bool ContainsHttps(IReadOnlyCollection<string> urls)
    {
        foreach (var url in urls)
        {
            if (!string.IsNullOrWhiteSpace(url) && url.Trim().StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    /// <summary>
    /// 校验监听地址协议一致：SAEA 的 UseSsl 对所有监听端口生效，不支持 http 与 https 混配
    /// </summary>
    /// <param name="urls">监听地址列表</param>
    /// <exception cref="NotSupportedException">同时包含 http:// 与 https:// 地址</exception>
    internal static void EnsureConsistentSchemes(IReadOnlyCollection<string> urls)
    {
        var hasHttp = false;
        var hasHttps = false;
        foreach (var url in urls)
        {
            if (string.IsNullOrWhiteSpace(url)) continue;
            var trimmed = url.Trim();
            if (trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                hasHttps = true;
            else if (trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
                hasHttp = true;
        }

        if (hasHttp && hasHttps)
            throw new NotSupportedException("不支持同时配置 http:// 与 https:// 监听地址（SAEA 的 UseSsl 会对所有监听端口生效）：" + string.Join(", ", urls));
    }

    /// <summary>
    /// 解析 TLS 证书：优先 Kestrel 标准默认证书配置，其次当前用户证书库中的本地主机开发证书
    /// </summary>
    /// <param name="configuration">应用配置</param>
    /// <param name="contentRootPath">内容根目录，用于解析相对证书路径</param>
    /// <returns>带私钥的服务器证书</returns>
    /// <exception cref="InvalidOperationException">配置的证书不存在或无法加载，或未找到任何可用证书</exception>
    internal static X509Certificate2 Resolve(IConfiguration configuration, string contentRootPath)
    {
        var configuredPath = configuration[CertificatePathKey];
        if (!string.IsNullOrWhiteSpace(configuredPath))
        {
            var basePath = string.IsNullOrWhiteSpace(contentRootPath) ? Directory.GetCurrentDirectory() : contentRootPath;
            var fullPath = Path.IsPathRooted(configuredPath)
                ? Path.GetFullPath(configuredPath)
                : Path.GetFullPath(Path.Combine(basePath, configuredPath));

            if (!File.Exists(fullPath))
                throw new InvalidOperationException($"已启用 https:// 监听，但配置 {CertificatePathKey} 指定的证书文件不存在：{fullPath}");

            var password = configuration[CertificatePasswordKey];
            try
            {
                return SaeaCertificateLoader.FromPfx(fullPath, password);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"已启用 https:// 监听，但加载 {CertificatePathKey} 指定的证书失败（{fullPath}）：{ex.Message}", ex);
            }
        }

        var developmentCertificate = FindDevelopmentCertificate();
        if (developmentCertificate != null)
            return developmentCertificate;

        throw new InvalidOperationException(
            $"已启用 https:// 监听，但未找到可用 TLS 证书。请配置 {CertificatePathKey}（可选 {CertificatePasswordKey}，相对路径基于内容根目录），" +
            "或执行 dotnet dev-certs https --trust 生成并信任当前用户的 ASP.NET Core HTTPS 开发证书。");
    }

    static X509Certificate2? FindDevelopmentCertificate()
    {
        using var store = new X509Store(StoreName.My, StoreLocation.CurrentUser);
        store.Open(OpenFlags.ReadOnly);

        var now = DateTime.UtcNow;
        X509Certificate2? selected = null;
        foreach (var certificate in store.Certificates)
        {
            if (!certificate.HasPrivateKey) continue;
            if (certificate.NotBefore.ToUniversalTime() > now || certificate.NotAfter.ToUniversalTime() <= now) continue;
            if (!IsLocalhostSubject(certificate)) continue;
            if (selected == null || certificate.NotAfter > selected.NotAfter)
                selected = certificate;
        }
        return selected;
    }

    static bool IsLocalhostSubject(X509Certificate2 certificate)
    {
        try
        {
            return string.Equals(certificate.GetNameInfo(X509NameType.SimpleName, false), "localhost", StringComparison.OrdinalIgnoreCase);
        }
        catch (CryptographicException)
        {
            return false;
        }
    }
}
