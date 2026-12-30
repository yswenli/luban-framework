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
*命名空间：LuBan.Web.Core.Attributes
*文件名： ApiLogMiddleware
*版本号： V1.0.0.0
*唯一标识：00000000-0000-0000-0000-000000000008
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/09/11 00:00:00
*描述：接口调用日志中间件
*
*=================================================
*修改标记
*修改时间：2026/12/30 18:30:00
*修改人： yswenli
*版本号： v2026.12.29.2
*描述：迁移到 SAEA.Mvc 宿主、过滤器、结果与认证适配
*
*****************************************************************************/
namespace LuBan.Web.Core.Attributes;

/// <summary>
/// 接口调用日志中间件，包裹下游管道统一记录所有 HTTP 状态码的 API 日志。
/// 标记 [NoApiLog] 的端点与 WebSocket 请求跳过日志记录。
/// </summary>
/// <param name="next"></param>
public class ApiLogMiddleware(RequestDelegate next)
{
    private readonly RequestDelegate _next = next;
    private const int LogBodyMaxLength = 10 * 1024;

    /// <summary>
    /// 内部标记：动作标记 NoApiLogAttribute 时跳过日志
    /// </summary>
    internal const string NoApiLogItemKey = "__LuBanNoApiLog";

    /// <summary>
    /// 内部标记：统一结果过滤器写入的响应日志文本
    /// </summary>
    internal const string ResultLogItemKey = "__LuBanResultLog";

    /// <summary>
    /// 内部标记：统一结果过滤器写入的响应状态码
    /// </summary>
    internal const string ResultStatusItemKey = "__LuBanResultStatus";

    /// <summary>
    /// Invoke
    /// </summary>
    /// <param name="context"></param>
    /// <returns></returns>
    public async Task Invoke(SAEA.MVC.Hosting.HttpContext context)
    {
        if (IsWebSocketRequest(context))
        {
            await _next(context);
            return;
        }

        var stopwatch = Stopwatch.StartNew();
        string input;
        try
        {
            input = await ApiLogAttribute.ReadBodyForLogAsync(context);
        }
        catch
        {
            input = string.Empty;
        }
        var url = context.Request.GetRequestUrl();
        try
        {
            await _next(context);
        }
        finally
        {
            stopwatch.Stop();
            if (context.Items.TryGetValue(NoApiLogItemKey, out var skip) && skip is true)
            {
                // 标记 NoApiLog 的动作跳过日志记录
            }
            else
            {
                var statusCode = (int)context.Response.Status;
                if (context.Items.TryGetValue(ResultStatusItemKey, out var statusValue) && statusValue is int capturedStatus)
                    statusCode = capturedStatus;
                string output;
                if (context.Items.TryGetValue(ResultLogItemKey, out var logValue) && logValue is string capturedLog)
                {
                    output = capturedLog.Length > LogBodyMaxLength ? capturedLog[..LogBodyMaxLength] : capturedLog;
                }
                else if (context.HasStarted)
                {
                    output = "[stream]";
                }
                else
                {
                    output = string.Empty;
                }

                long userId = 0;
                try
                {
                    userId = SessionUser.UserId;
                }
                catch
                {
                }
                try
                {
                    Logger.ApiCallLog(
                        context.TraceIdentifier,
                        context.GetClientIp(),
                        url,
                        context.Request.Method,
                        SerializeUtil.Serialize(context.Request.Headers),
                        input.Length > LogBodyMaxLength ? input[..LogBodyMaxLength] : input,
                        stopwatch.ElapsedMilliseconds,
                        statusCode,
                        output,
                        userId.ToString(),
                        null);
                }
                catch
                {
                }
            }
        }
    }

    /// <summary>
    /// 判断是否为 WebSocket 升级请求
    /// </summary>
    /// <param name="context">当前请求上下文</param>
    /// <returns>是 WebSocket 请求时返回 true</returns>
    static bool IsWebSocketRequest(SAEA.MVC.Hosting.HttpContext context)
    {
        if (context.Response.IsUpgraded) return true;
        if (context.Request?.Headers != null && context.Request.Headers.TryGetValue("Upgrade", out var upgrade) && !string.IsNullOrEmpty(upgrade)
            && upgrade.IndexOf("websocket", StringComparison.OrdinalIgnoreCase) >= 0)
            return true;
        return false;
    }
}

/// <summary>
/// 接口调用日志中间件扩展
/// </summary>
public static class ApiLogMiddlewareExtensions
{
    /// <summary>
    /// 使用接口调用日志中间件
    /// </summary>
    /// <param name="app"></param>
    /// <returns></returns>
    public static SAEAMvcApplication UseApiLog(this SAEAMvcApplication app)
    {
        return app.Use(next => new ApiLogMiddleware(next).Invoke);
    }
}
