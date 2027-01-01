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
*命名空间：WebApplication1.Controllers.Mobile
*文件名： AuthController.cs
*版本号： V1.0.0.0
*唯一标识：637639f9-695e-4f33-aa7d-2f0867d3b963
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/7/13 12:05:30
*描述：AuthController 控制器
*
*=================================================
*修改标记
*修改时间：2026/12/31 10:40:00
*修改人： yswenli
*版本号： V1.0.0.0
*描述：登录成功后在启用在线用户时写入会话记录
*
*****************************************************************************/

using Lazy.Captcha.Core;

using Yitter.IdGenerator;

namespace WebApplication1.Controllers.Mobile;

/// <summary>
/// Auth
/// </summary>
[ForbiddenAccess]
public class AuthController : BaseMobileController
{
    /// <summary>
    /// Auth
    /// </summary>
    public AuthController()
    {

    }

    /// <summary>
    /// Login
    /// </summary>
    /// <param name="input"></param>
    /// <returns></returns>
    [AllowAnonymous, HttpPost, DisplayName("Login"), AllowAccess]
    public async Task<Result> Login([Required(ErrorMessage = "请输入用户名或密码"), FromBody] UserLoginInput input)
    {
        var user = await new DbRepository<DbUser>()
            .Includes(q => q.UserRoles, w => w.SysRole)
            .FirstAsync(q => q.Id == LuBanOrmConst.SuperAdminId);
        var token = CreateJwtToken(user, "");
        // 在线用户过滤器读取会话，登录不写入会导致带有效 JWT 的请求被判为会话不存在返回 401
        if (HostingOptions.Default.AppOptions.OnlineUser.Enabled)
        {
            var userAgent = HttpContext.GetHeader("User-Agent") ?? "";
            await OnlineUserStoreProvider.Store.WriteAsync(new OnlineUserSession
            {
                UserId = user.Id,
                TenantId = user.TenantId ?? LuBanOrmConst.DefaultTenantId,
                UserName = user.RealName ?? user.Account ?? "",
                LoginTime = DateTime.UtcNow,
                LastActiveTime = DateTime.UtcNow,
                Ip = ClientIP ?? "",
                Device = HtmlUtil.GetDeviceInfo(userAgent)?.Item1 ?? ""
            });
        }
        return SuccessResult(token);
    }

    /// <summary>
    /// Test
    /// </summary>
    /// <returns></returns>
    [HttpGet]
    public Result Test()
    {
        return SuccessResult(SessionUser.UserId);
    }

    /// <summary>
    /// 获取验证码
    /// </summary>
    /// <returns></returns>
    [AllowAnonymous]
    [DisplayName("获取验证码"), HttpGet]
    public Result GetCaptcha()
    {
        ICaptcha captcha = DiContainer.Instance.GetRequiredService<ICaptcha>();
        var codeId = YitIdHelper.NextId().ToString();
        var captchas = captcha.Generate(codeId, 180);
        return SuccessResult(new { Id = codeId, Img = captchas.Base64 });
    }
}
