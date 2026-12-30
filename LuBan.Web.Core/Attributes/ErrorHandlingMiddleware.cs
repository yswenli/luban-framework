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
*命名空间：LuBan.Web.Core.Attributes
*文件名： ErrorHandlingMiddleware
*版本号： V1.0.0.0
*唯一标识：5404f4d4-de9e-4d0a-b519-e35f0b304eba
*当前的用户域：yswenli
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2022/7/14 14:03:14
*描述：异常处理中间件
*
*=====================================================================
*修改标记
*修改时间：2026/12/30 18:50:00
*修改人： yswenli
*版本号： v2026.12.29.2
*描述：异常处理前解包 SAEA 调用包装异常，保留业务异常与错误请求状态码
*
*****************************************************************************/
namespace LuBan.Web.Core.Attributes;

/// <summary>
/// 异常处理中间件
/// </summary>
/// <param name="next"></param>
public class ErrorHandlingMiddleware(RequestDelegate next)
{
    private readonly RequestDelegate _next = next;

    /// <summary>
    /// Invoke
    /// </summary>
    /// <param name="context"></param>
    /// <returns></returns>
    public async Task Invoke(SAEA.MVC.Hosting.HttpContext context)
    {
        var userId = 0L;
        var url = string.Empty;
        string input = string.Empty;
        var stopwatch = Stopwatch.StartNew();
        try
        {
            if (_next != null)
            {
                if (SessionUser.UserId > 0)
                {
                    userId = SessionUser.UserId;
                }
                url = context.Request.GetRequestUrl();
                input = await ApiLogAttribute.ReadBodyForLogAsync(context);
                await _next.Invoke(context);
            }
        }
        catch (Exception ex)
        {
            try
            {
                if (!context.HasStarted)
                {
                    await HandleExceptionAsync(context, ex, url, input, userId, stopwatch);
                }
            }
            catch { }
        }
    }

    /// <summary>
    /// 异常处理
    /// </summary>
    /// <param name="context"></param>
    /// <param name="ex"></param>
    /// <param name="url"></param>
    /// <param name="input"></param>
    /// <param name="userId"></param>
    /// <param name="stopwatch"></param>
    private static async Task HandleExceptionAsync(SAEA.MVC.Hosting.HttpContext context, Exception ex,
        string url,
        string input,
        long userId,
        Stopwatch stopwatch)
    {
        if (context == null || ex == null) return;

        // SAEA 会把调用异常包进 AggregateException / TargetInvocationException，先解包再按类型处理
        var innerException = ApiLogAttribute.UnwrapException(ex);

        if (ApiLogAttribute.IsBadRequestException(innerException))
        {
            await LuBan.Web.SaeaAdapter.SaeaContext.WriteResponseAsync(context, string.Empty, statusCode: 400, contentType: "application/json");
            stopwatch.Stop();
            Logger.Warn($"BadHttpRequestException: {innerException?.Message}");
            return;
        }

        if (innerException is FriendlyException friendlyException)
        {
            var message = new Fail(friendlyException).ToJson();
            if (message.IsNotNullOrEmpty())
            {
                await LuBan.Web.SaeaAdapter.SaeaContext.WriteResponseAsync(context, message, statusCode: friendlyException.HttpStatusCode, contentType: "application/json; charset=utf-8");
                stopwatch.Stop();
                return;
            }
        }

        var result = SerializeUtil.Serialize(new Fail("Server API error, please contact administrator support to resolve this issue.", 500));
        await LuBan.Web.SaeaAdapter.SaeaContext.WriteResponseAsync(context, result, statusCode: 500, contentType: "application/json");
        stopwatch.Stop();
        try
        {
            Logger.ApiErrorLog(context.TraceIdentifier,
                    context.GetClientIp(),
                    url,
                    context.Request.Method,
                    SerializeUtil.Serialize(context.Request.Headers),
                    input,
                    stopwatch.ElapsedMilliseconds,
                    (int)HttpStatusCode.InternalServerError,
                    result,
                    userId.ToString(),
                    ex);
        }
        catch
        {
            Logger.ErrorWithOutEvent(ex);
        }
    }
}

/// <summary>
/// 异常处理中间件
/// </summary>
public static class ErrorHandlingExtends
{
    /// <summary>
    /// 异常处理中间件
    /// </summary>
    /// <param name="app"></param>
    /// <returns></returns>
    public static SAEAMvcApplication UseErrorHandler(this SAEAMvcApplication app)
    {
        return app.Use(next => new ErrorHandlingMiddleware(next).Invoke);
    }
}
