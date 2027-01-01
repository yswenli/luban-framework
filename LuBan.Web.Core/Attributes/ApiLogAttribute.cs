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
*文件名： ApiLogAttribute
*版本号： V1.0.0.0
*唯一标识：ec89ef3c-3581-4fb4-8fa7-ffecbf40a694
*当前的用户域：yswenli
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2022/7/14 14:02:14
*描述：接口调用日志
*
*=====================================================================
*修改标记
*修改时间：2026/12/31 10:30:00
*修改人： yswenli
*版本号： v2026.12.29.2
*描述：未分类异常返回 500 前记录错误日志（请求方法与路径、异常堆栈）
*
*****************************************************************************/
namespace LuBan.Web.Core.Attributes;

/// <summary>
/// 接口调用日志,可使用NoApiLogAttribute移除。
/// 日志记录已迁移至 ApiLogMiddleware，此处仅保留异常处理。
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public class ApiLogAttribute : BaseFilterAttribute, IAsyncActionFilter, IAsyncExceptionFilter, IAsyncResultFilter, IOrderedFilter
{
    /// <summary>
    /// 过滤器执行顺序，固定为 99999 使该过滤器排在最后执行。
    /// </summary>
    public new int Order => 99999;

    /// <summary>
    /// 执行前
    /// </summary>
    /// <param name="context"></param>
    /// <param name="next"></param>
    /// <returns></returns>
    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        // 供控制器 RouteData 属性读取当前路由值
        context.HttpContext.Items["__LuBanRouteData"] = context.RouteData;
        if (context.HasAttribute<NoApiLogAttribute>())
        {
            context.HttpContext.Items[ApiLogMiddleware.NoApiLogItemKey] = true;
        }
        await next.Invoke();
    }

    /// <summary>
    /// 读取请求body用于日志记录；multipart及二进制内容不读取原文，仅记录元信息
    /// </summary>
    internal static async Task<string> ReadBodyForLogAsync(SAEA.MVC.Hosting.HttpContext httpContext)
    {
        try
        {
            var request = httpContext.Request;
            var contentType = GetContentType(request);
            if (contentType?.StartsWith("multipart/", StringComparison.OrdinalIgnoreCase) == true)
            {
                return $"[multipart: {contentType}, {GetContentLengthText(request)}]";
            }
            if (!IsFormContentType(contentType) && !IsTextualContentType(contentType))
            {
                return $"[binary: {contentType}, {GetContentLengthText(request)}]";
            }
            var body = await httpContext.GetRequestBodyTextAsync();
            return body.IsNotNullOrEmpty() ? $"body={body}" : string.Empty;
        }
        catch (Exception ex)
        {
            Logger.Warn("读取请求body用于日志记录失败", ex);
            return string.Empty;
        }
    }

    /// <summary>
    /// 判断请求体是否需要被日志读取（文本类且非 multipart）。
    /// 仅在需要读取时才启用缓冲：multipart/二进制大文件（如上传）不应被整体缓冲到内存/磁盘。
    /// </summary>
    internal static bool ShouldBufferRequestBody(SAEA.MVC.Hosting.HttpContext httpContext)
    {
        var request = httpContext.Request;
        var contentType = GetContentType(request);
        if (contentType?.StartsWith("multipart/", StringComparison.OrdinalIgnoreCase) == true)
        {
            return false;
        }
        if (!IsFormContentType(contentType) && !IsTextualContentType(contentType))
        {
            return false;
        }
        return true;
    }

    /// <summary>
    /// 读取请求内容类型，缺失时返回 null
    /// </summary>
    static string? GetContentType(SAEA.Http.HttpRequest request)
    {
        if (request?.Headers != null && request.Headers.TryGetValue("Content-Type", out var value))
            return value;
        return null;
    }

    /// <summary>
    /// 读取请求内容长度文本
    /// </summary>
    static string GetContentLengthText(SAEA.Http.HttpRequest request)
    {
        if (request?.Headers != null && request.Headers.TryGetValue("Content-Length", out var value) && !string.IsNullOrEmpty(value))
            return $"{value} bytes";
        return $"{request?.ContentLength ?? 0} bytes";
    }

    /// <summary>
    /// 判断是否为表单内容类型
    /// </summary>
    static bool IsFormContentType(string? contentType)
    {
        if (string.IsNullOrWhiteSpace(contentType)) return false;
        return contentType.StartsWith("application/x-www-form-urlencoded", StringComparison.OrdinalIgnoreCase)
            || contentType.StartsWith("multipart/", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// 判断是否为可安全按文本读取的ContentType
    /// </summary>
    static bool IsTextualContentType(string? contentType)
    {
        if (string.IsNullOrWhiteSpace(contentType)) return true;
        var mime = contentType.Split(';')[0].Trim();
        return mime.StartsWith("text/", StringComparison.OrdinalIgnoreCase)
            || mime.Equals("application/json", StringComparison.OrdinalIgnoreCase)
            || mime.Equals("application/xml", StringComparison.OrdinalIgnoreCase)
            || mime.EndsWith("+json", StringComparison.OrdinalIgnoreCase)
            || mime.EndsWith("+xml", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// 异常处理
    /// </summary>
    /// <param name="context"></param>
    /// <returns></returns>
    public Task OnExceptionAsync(ExceptionContext context)
    {
        if (context.HttpContext.HasStarted)
        {
            context.ExceptionHandled = true;
            return Task.CompletedTask;
        }

        // SAEA 调用 action 会把同步/异步异常包进 AggregateException（可能还有反射的 TargetInvocationException），
        // 先解包再按业务异常/错误请求分类，避免统一落成 500
        var exception = UnwrapException(context.Exception);

        if (exception is FriendlyException friendlyException)
        {
            var message = new Fail(friendlyException).ToJson();
            context.Result = new ContentResult(message, (HttpStatusCode)friendlyException.HttpStatusCode)
            {
                ContentType = "application/json; charset=utf-8"
            };
        }
        else if (IsBadRequestException(exception))
        {
            context.Result = new ContentResult(string.Empty, HttpStatusCode.BadRequest)
            {
                ContentType = "application/json; charset=utf-8"
            };
        }
        else
        {
            // 未分类异常统一回 500，必须先落错误日志，否则堆栈丢失无法定位
            var path = context.HttpContext != null ? SaeaContext.GetRequestPath(context.HttpContext) : string.Empty;
            if (exception != null)
            {
                Logger.Error($"接口未处理异常：{context.HttpContext?.Request?.Method} {path}", exception);
            }
            var result = SerializeUtil.Serialize(new Fail("Server API error, please contact administrator support to resolve this issue.", 500));
            context.Result = new ContentResult(result, HttpStatusCode.InternalServerError)
            {
                ContentType = "application/json"
            };
        }
        context.ExceptionHandled = true;
        return Task.CompletedTask;
    }

    /// <summary>
    /// 判断是否为错误请求异常
    /// </summary>
    /// <param name="exception">待判断异常</param>
    /// <returns>属于错误请求异常时返回 true</returns>
    internal static bool IsBadRequestException(Exception? exception)
    {
        exception = UnwrapException(exception);
        if (exception == null) return false;
        if (exception is JsonException) return true;
        var typeName = exception.GetType().Name;
        return string.Equals(typeName, "BadHttpRequestException", StringComparison.Ordinal);
    }

    /// <summary>
    /// 解包聚合异常与反射包装异常，返回真正的业务异常
    /// </summary>
    /// <param name="exception">待解包异常</param>
    /// <returns>最内层异常；入参为 null 时返回 null</returns>
    internal static Exception? UnwrapException(Exception? exception)
    {
        while (exception != null)
        {
            if (exception is AggregateException aggregate && aggregate.InnerException != null)
            {
                exception = aggregate.InnerException;
                continue;
            }
            if (exception is System.Reflection.TargetInvocationException target && target.InnerException != null)
            {
                exception = target.InnerException;
                continue;
            }
            break;
        }
        return exception;
    }

    /// <summary>
    /// 执行后
    /// </summary>
    /// <param name="context"></param>
    /// <param name="next"></param>
    /// <returns></returns>
    public override async Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
    {
        await next.Invoke();
    }
}

/// <summary>
/// 不记录api日志
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public class NoApiLogAttribute : Attribute
{
}
