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
*命名空间：LuBan.Web.SaeaAdapter
*文件名： SaeaContext
*版本号： V1.0.0.0
*唯一标识：15c196f4-c279-4171-9ad0-5fb371dc6146
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/12/30 12:00:00
*描述：SAEA.Mvc 请求上下文适配助手，提供当前上下文、报头、Cookie、请求体与响应体访问。
*
*=================================================
*修改标记
*修改时间：2026/12/30 18:30:00
*修改人： yswenli
*版本号： V1.0.0.0
*描述：迁移到 SAEA.Mvc 宿主、过滤器、结果与认证适配
*
*****************************************************************************/
using System.Globalization;

namespace LuBan.Web.SaeaAdapter;

/// <summary>
/// SAEA.Mvc 请求上下文适配助手，提供当前上下文、报头、Cookie、请求体与响应体访问。
/// </summary>
public static class SaeaContext
{
    private const string SetCookieHeader = "Set-Cookie";

    /// <summary>
    /// 当前请求的 SAEA.Mvc 上下文；请求外或非 MVC 上下文返回 null
    /// </summary>
    public static HttpContext? Current => SAEA.MVC.Hosting.HttpContext.Current as HttpContext;

    /// <summary>
    /// 读取请求报头首个值，缺失时返回 null
    /// </summary>
    /// <param name="context">当前请求上下文</param>
    /// <param name="name">报头名，不区分大小写</param>
    /// <returns>报头值；不存在时为 null</returns>
    public static string? GetHeader(this HttpContext context, string name)
    {
        var values = context.GetHeaderValues(name);

        return values.Count > 0 ? values[0] : null;
    }

    /// <summary>
    /// 读取请求报头全部值，键不存在时返回空集合
    /// </summary>
    /// <param name="context">当前请求上下文</param>
    /// <param name="name">报头名，不区分大小写</param>
    /// <returns>报头值集合；不存在时为空集合</returns>
    public static IReadOnlyList<string> GetHeaderValues(this HttpContext context, string name)
    {
        if (context == null) throw new ArgumentNullException(nameof(context));

        if (string.IsNullOrWhiteSpace(name)) return Array.Empty<string>();

        // SAEA.Http 的报头字典把含冒号的值截成空串，原始报头文本可用时以它为准
        var rawValues = ParseRawHeaderValues(context.Request?.HeaderStr, name);

        if (rawValues.Count > 0) return rawValues;

        var headers = context.Request?.Headers;

        if (headers != null && headers.TryGetValue(name, out var value) && value != null)
            return new[] { value };

        return Array.Empty<string>();
    }

    /// <summary>
    /// 获取客户端 IP，优先 X-Forwarded-For 首值，回退远端地址与连接标识
    /// </summary>
    /// <param name="context">当前请求上下文</param>
    /// <returns>客户端 IP 文本；无法获取时为空字符串</returns>
    public static string GetClientIp(this HttpContext context)
    {
        if (context == null) throw new ArgumentNullException(nameof(context));

        var forwarded = context.GetHeader("X-Forwarded-For")
            ?? context.GetHeader("HTTP_X_FORWARDED_FOR")
            ?? context.GetHeader("X_FORWARDED_FOR");

        if (!string.IsNullOrWhiteSpace(forwarded))
        {
            var comma = forwarded.IndexOf(',');

            var first = (comma >= 0 ? forwarded.Substring(0, comma) : forwarded).Trim();

            if (first.Length > 0) return first;
        }

        var remote = context.GetHeader("REMOTE_ADDR");

        if (!string.IsNullOrWhiteSpace(remote)) return remote.Trim();

        return context.Request?.UserHostAddress ?? string.Empty;
    }

    /// <summary>
    /// 读取请求 Cookie 值，不存在时返回 null
    /// </summary>
    /// <param name="context">当前请求上下文</param>
    /// <param name="name">Cookie 名，区分大小写</param>
    /// <returns>Cookie 值；不存在时为 null</returns>
    public static string? GetCookie(this HttpContext context, string name)
    {
        if (context == null) throw new ArgumentNullException(nameof(context));

        if (string.IsNullOrEmpty(name)) return null;

        var cookies = context.Request?.Cookies;

        if (cookies != null && cookies.TryGetValue(name, out var cookie))
            return cookie?.Value;

        return null;
    }

    /// <summary>
    /// 追加 Set-Cookie 响应头
    /// </summary>
    /// <param name="context">当前请求上下文</param>
    /// <param name="name">Cookie 名</param>
    /// <param name="value">Cookie 值</param>
    /// <param name="expires">过期时间，为 null 表示会话 Cookie</param>
    /// <param name="path">生效路径</param>
    /// <param name="httpOnly">是否禁止脚本访问</param>
    /// <param name="secure">是否仅 HTTPS 发送</param>
    /// <param name="sameSite">SameSite 属性值，如 Lax/Strict/None</param>
    /// <remarks>
    /// SAEA.Http 响应报头集合每个键只能对应一个字符串值，这里把多条 Set-Cookie 以
    /// CRLF + "Set-Cookie: " 拼进同一个键值，由底层按原文逐行写出。
    /// </remarks>
    public static void AppendCookie(this HttpContext context, string name, string value, DateTimeOffset? expires = null, string path = "/", bool httpOnly = false, bool secure = false, string? sameSite = null)
    {
        if (context == null) throw new ArgumentNullException(nameof(context));
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Cookie 名不能为空", nameof(name));

        var builder = new StringBuilder();
        builder.Append(SanitizeHeaderToken(name));
        builder.Append('=');
        builder.Append(SanitizeHeaderToken(value));

        if (expires.HasValue)
        {
            builder.Append("; Expires=");
            builder.Append(expires.Value.ToUniversalTime().ToString("R", CultureInfo.InvariantCulture));
        }

        if (!string.IsNullOrEmpty(path))
        {
            builder.Append("; Path=");
            builder.Append(SanitizeHeaderToken(path));
        }

        if (httpOnly) builder.Append("; HttpOnly");
        if (secure) builder.Append("; Secure");

        if (!string.IsNullOrWhiteSpace(sameSite))
        {
            builder.Append("; SameSite=");
            builder.Append(SanitizeHeaderToken(sameSite));
        }

        var cookieLine = builder.ToString();
        var headers = context.Response.Headers;

        if (headers.TryGetValue(SetCookieHeader, out var existing) && !string.IsNullOrEmpty(existing))
            headers[SetCookieHeader] = existing + "\r\nSet-Cookie: " + cookieLine;
        else
            headers[SetCookieHeader] = cookieLine;
    }

    /// <summary>
    /// 删除 Cookie，写出空值与过期时间
    /// </summary>
    /// <param name="context">当前请求上下文</param>
    /// <param name="name">Cookie 名</param>
    /// <param name="path">生效路径</param>
    public static void DeleteCookie(this HttpContext context, string name, string path = "/")
    {
        context.AppendCookie(name, string.Empty, DateTimeOffset.UnixEpoch, path);
    }

    /// <summary>
    /// 读取请求体为可定位到开头的内存流；无请求体时返回空流
    /// </summary>
    /// <param name="context">当前请求上下文</param>
    /// <returns>可定位到开头的请求体内存流，调用方负责释放</returns>
    /// <remarks>
    /// 请求体流可定位时读取前后复位到开头；不可定位时从当前位置读取且无法复位。
    /// </remarks>
    public static async Task<MemoryStream> GetRequestBodyAsync(this HttpContext context)
    {
        if (context == null) throw new ArgumentNullException(nameof(context));

        var result = new MemoryStream();
        var body = context.Request?.Body;

        if (body == null) return result;

        var canSeek = body.CanSeek;

        if (canSeek) body.Position = 0;

        try
        {
            await body.CopyToAsync(result).ConfigureAwait(false);
        }
        catch
        {
            result.Dispose();
            throw;
        }
        finally
        {
            if (canSeek) body.Position = 0;
        }

        result.Position = 0;
        return result;
    }

    /// <summary>
    /// 读取请求体为字节数组，无请求体时返回空数组
    /// </summary>
    /// <param name="context">当前请求上下文</param>
    /// <returns>请求体字节数组</returns>
    public static async Task<byte[]> GetRequestBodyBytesAsync(this HttpContext context)
    {
        using var ms = await context.GetRequestBodyAsync().ConfigureAwait(false);

        return ms.ToArray();
    }

    /// <summary>
    /// 读取请求体文本，默认按 UTF-8 解码并最多读取 maxLength 个字符
    /// </summary>
    /// <param name="context">当前请求上下文</param>
    /// <param name="maxLength">最大读取字符数，小于等于 0 表示不限长度</param>
    /// <param name="encoding">文本编码，默认 UTF-8</param>
    /// <returns>请求体文本；无请求体时为空字符串</returns>
    public static async Task<string> GetRequestBodyTextAsync(this HttpContext context, int maxLength = 64 * 1024, Encoding? encoding = null)
    {
        if (context == null) throw new ArgumentNullException(nameof(context));

        encoding ??= Encoding.UTF8;

        var body = context.Request?.Body;

        if (body == null) return string.Empty;

        var canSeek = body.CanSeek;

        if (canSeek) body.Position = 0;

        try
        {
            var text = await body.ReadToEndAsync(encoding, maxLength, leaveOpen: true).ConfigureAwait(false);

            if (maxLength > 0 && text.Length > maxLength)
                text = text.Substring(0, maxLength);

            return text ?? string.Empty;
        }
        finally
        {
            if (canSeek) body.Position = 0;
        }
    }

    /// <summary>
    /// 获取可写响应体流
    /// </summary>
    /// <param name="context">当前请求上下文</param>
    /// <returns>当前响应体流</returns>
    public static Stream GetResponseBody(this HttpContext context)
    {
        if (context == null) throw new ArgumentNullException(nameof(context));

        return context.ResponseBody;
    }

    /// <summary>
    /// 设置自定义响应体包装流，由框架把结果正文经包装写出
    /// </summary>
    /// <param name="context">当前请求上下文</param>
    /// <param name="body">自定义响应体流，不能为 null</param>
    public static void SetResponseBody(this HttpContext context, Stream body)
    {
        if (context == null) throw new ArgumentNullException(nameof(context));
        if (body == null) throw new ArgumentNullException(nameof(body));

        context.ResponseBody = body;
    }

    /// <summary>
    /// 获取响应是否已经开始写出
    /// </summary>
    /// <param name="context">当前请求上下文</param>
    /// <returns>已开始写出返回 true</returns>
    public static bool HasStarted(this HttpContext context)
    {
        if (context == null) throw new ArgumentNullException(nameof(context));

        return context.HasStarted;
    }

    /// <summary>
    /// 直接向响应体写入文本并刷新，可指定状态码与内容类型
    /// </summary>
    /// <param name="context">当前请求上下文</param>
    /// <param name="text">待写入文本</param>
    /// <param name="encoding">文本编码，默认 UTF-8</param>
    /// <param name="statusCode">HTTP 状态码，默认 200</param>
    /// <param name="contentType">响应内容类型，默认 text/plain; charset=utf-8</param>
    /// <returns>写入并刷新完成的任务</returns>
    public static async Task WriteResponseAsync(this HttpContext context, string text, Encoding? encoding = null, int statusCode = 200, string contentType = "text/plain; charset=utf-8")
    {
        if (context == null) throw new ArgumentNullException(nameof(context));

        context.Response.Status = (System.Net.HttpStatusCode)statusCode;
        if (!string.IsNullOrEmpty(contentType))
            context.Response.ContentType = contentType;

        var body = context.ResponseBody;
        var bytes = (encoding ?? Encoding.UTF8).GetBytes(text ?? string.Empty);

        if (bytes.Length > 0)
            await body.WriteAsync(bytes, 0, bytes.Length).ConfigureAwait(false);

        await body.FlushAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// 获取不含查询串的请求路径，无法获取时返回 "/"
    /// </summary>
    /// <param name="context">当前请求上下文</param>
    /// <returns>以 / 开头的请求路径</returns>
    public static string GetRequestPath(this HttpContext context)
    {
        if (context == null) throw new ArgumentNullException(nameof(context));

        var raw = context.Request?.RelativeUrl;

        if (string.IsNullOrEmpty(raw)) raw = context.Request?.Url;

        if (string.IsNullOrEmpty(raw)) return "/";

        var end = raw.IndexOfAny(new[] { '?', '#' });

        if (end >= 0) raw = raw.Substring(0, end);

        if (raw.Length == 0) return "/";

        if (raw[0] != '/') raw = "/" + raw;

        return raw;
    }

    /// <summary>
    /// 获取原始请求目标中的查询串，包含前导问号，无查询串时为空字符串
    /// </summary>
    /// <param name="context">当前请求上下文</param>
    /// <returns>查询串文本；无查询串时为空字符串</returns>
    public static string GetRequestQueryString(this HttpContext context)
    {
        if (context == null) throw new ArgumentNullException(nameof(context));

        var raw = context.Request?.RelativeUrl;

        if (string.IsNullOrEmpty(raw)) raw = context.Request?.Url;

        if (string.IsNullOrEmpty(raw)) return string.Empty;

        var question = raw.IndexOf('?');

        if (question < 0) return string.Empty;

        var fragment = raw.IndexOf('#', question);

        return fragment > question ? raw.Substring(question, fragment - question) : raw.Substring(question);
    }

    /// <summary>
    /// 从原始请求报头文本解析指定报头的全部值
    /// </summary>
    /// <param name="headerStr">原始报头文本，首行为请求行</param>
    /// <param name="name">报头名，不区分大小写</param>
    /// <returns>报头值集合</returns>
    private static List<string> ParseRawHeaderValues(string? headerStr, string name)
    {
        var values = new List<string>();

        if (string.IsNullOrEmpty(headerStr)) return values;

        var lines = headerStr.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
        var skippedRequestLine = false;

        foreach (var rawLine in lines)
        {
            var line = rawLine;

            if (!skippedRequestLine)
            {
                if (line.Length == 0) continue;

                skippedRequestLine = true;
                continue;
            }

            if (line.Length == 0) continue;

            var colon = line.IndexOf(':');

            if (colon <= 0) continue;

            var key = line.Substring(0, colon).Trim();

            if (key.Length == 0 || key.IndexOf(' ') >= 0 || key.IndexOf('\t') >= 0) continue;

            if (!string.Equals(key, name, StringComparison.OrdinalIgnoreCase)) continue;

            values.Add(line.Substring(colon + 1).Trim());
        }

        return values;
    }

    /// <summary>
    /// 去除报头属性中的换行符，避免写入响应头时发生头注入
    /// </summary>
    /// <param name="value">待清理文本</param>
    /// <returns>去除 CR/LF 后的文本</returns>
    private static string SanitizeHeaderToken(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;

        return value.Replace("\r", string.Empty).Replace("\n", string.Empty);
    }
}
