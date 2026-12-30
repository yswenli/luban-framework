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
*命名空间：LuBan.Web.Core.Jwt
*文件名： JwtConfigureService
*版本号： V1.0.0.0
*唯一标识：e59171c1-bc7b-4bb0-8ecb-52c6cf9a468f
*当前的用户域：yswenli
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2022/7/14 13:40:46
*描述：Startup 中配置jwt
*
*=====================================================================
*修改标记
*修改时间：2026/12/30 18:30:00
*修改人： yswenli
*版本号： v2026.12.29.2
*描述：迁移到 SAEA.Mvc 宿主、过滤器、结果与认证适配
*
*****************************************************************************/
namespace LuBan.Web.Core.Jwt;

/// <summary>
/// Startup 中配置jwt
/// </summary>
public static class JwtConfigureService
{
    /// <summary>
    /// 在 SAEA.Mvc 宿主上配置 JWT Bearer 认证与授权结果处理
    /// </summary>
    /// <param name="app">SAEA MVC 应用</param>
    /// <param name="hostingOptions">宿主配置</param>
    public static void ConfigureJwtBearer(this SAEAMvcApplication app, HostingOptions hostingOptions)
    {
        ConsoleUtil.WriteLineWithCount("正在初始化jwt校验", color: ConsoleColor.Green);
        var jwtConfig = hostingOptions.AppOptions.JwtAuthConfig;

        if (jwtConfig == null || string.IsNullOrWhiteSpace(jwtConfig.Secret))
            throw new InvalidOperationException("JWT Secret 未配置，请在 appsettings.json 中设置 tokenManagement.Secret");

        // 与 JwtEncryption 保持一致：去掉 base64: 前缀后按 UTF-8 字节作为 HMAC 密钥，
        // 不把前缀传给 SAEA，避免 SAEA 再按 Base64 解码导致与旧 token 不互认
        var secret = jwtConfig.Secret;
        if (secret.StartsWith("base64:", StringComparison.OrdinalIgnoreCase))
            secret = secret["base64:".Length..];

        app.UseJwtBearer(x =>
        {
            x.RequireHttpsMetadata = true;
            x.Secret = secret;
            x.Issuer = jwtConfig.Issuer;
            x.Audience = jwtConfig.Audience;
            x.ValidateIssuer = true;
            x.ValidateAudience = true;
            x.ValidateLifetime = true;
            x.ClockSkew = TimeSpan.FromSeconds(30);
            x.NameClaimType = "unique_name";
            x.RoleClaimType = "role";
            x.Events = new JwtBearerEvents
            {
                OnAuthenticationFailed = context =>
                {
                    Logger.Warn("JWT 验证失败", context.Exception, context.Token);
                    return Task.CompletedTask;
                },
                OnMessageReceived = context =>
                {
                    context.Token = context.HttpContext.Request.GetJwtToken();
                    return Task.CompletedTask;
                }
            };
            x.AuthorizationResultHandler = (context, isAuthenticated) =>
                AuthorizationMiddlewareResultHandler.HandleAsync(context, isAuthenticated);
        });
    }
}
