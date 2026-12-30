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
*命名空间：LuBan.Web.Core.Auth
*文件名： SignatureValidatedContext
*版本号： V1.0.0.0
*唯一标识：fd2acb8a-c6c3-41bc-93d0-9d45b87d678f
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2023/12/5 10:27:49
*描述：Signature 身份验证已验证上下文
*
*=================================================
*修改标记
*修改时间：2026/12/30 18:30:00
*修改人： yswenli
*版本号： v2026.12.29.2
*描述：迁移到 SAEA.Mvc 宿主、过滤器、结果与认证适配
*
*****************************************************************************/
namespace LuBan.Web.Core.Auth;

/// <summary>
/// Signature 身份验证已验证上下文
/// </summary>
public class SignatureValidatedContext
{
    /// <summary>
    /// Signature 身份验证已验证上下文
    /// </summary>
    /// <param name="context">当前请求上下文</param>
    /// <param name="scheme">认证方案名</param>
    /// <param name="options">签名认证选项</param>
    public SignatureValidatedContext(SAEA.MVC.Hosting.HttpContext context,
        string scheme,
        SignatureAuthenticationOptions options)
    {
        Context = context;
        Scheme = scheme;
        Options = options;
    }

    /// <summary>
    /// 当前请求上下文
    /// </summary>
    public SAEA.MVC.Hosting.HttpContext Context { get; }

    /// <summary>
    /// 认证方案名
    /// </summary>
    public string Scheme { get; }

    /// <summary>
    /// 签名认证选项
    /// </summary>
    public SignatureAuthenticationOptions Options { get; }

    /// <summary>
    /// 身份标识
    /// </summary>
    public string AccessKey { get; set; }

    /// <summary>
    /// 密钥
    /// </summary>
    public string AccessSecret { get; set; }
}
