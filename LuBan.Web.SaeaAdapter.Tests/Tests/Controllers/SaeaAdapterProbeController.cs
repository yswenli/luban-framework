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
*命名空间：LuBan.Web.SaeaAdapter.Tests.Controllers
*文件名： SaeaAdapterProbeController
*版本号： V1.0.0.0
*唯一标识：8516d335-3ada-4bf3-8973-686378e19cf2
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/12/30 12:00:00
*描述：适配层端到端用例的探针控制器，覆盖上下文、Cookie 与响应体助手。
*
*=================================================
*修改标记
*修改时间：2026/12/30 12:00:00
*修改人： yswenli
*版本号： V1.0.0.0
*描述：新增，提供上下文读取、请求体、响应体、Cookie 与自定义响应体包装入口。
*
*****************************************************************************/
using System.Net;
using System.Text;

using LuBan.Web.SaeaAdapter.Tests.Tests.Support;

using SAEA.MVC.Attributes;
using SAEA.MVC.Controllers;
using SAEA.MVC.Results;

namespace LuBan.Web.SaeaAdapter.Tests.Controllers;

/// <summary>
/// 适配层端到端用例的探针控制器，覆盖上下文、Cookie 与响应体助手。
/// </summary>
public class SaeaAdapterProbeController : Controller
{
    /// <summary>
    /// 最近一次自定义响应体请求创建的记录流，供用例校验包装写入。
    /// </summary>
    public static RecordingStream? LastRecording { get; set; }

    /// <summary>
    /// 读取当前上下文、自定义报头与客户端 IP，返回以竖线分隔的结果。
    /// </summary>
    /// <returns>上下文探测结果文本</returns>
    [HttpGet("saeaadapter/context")]
    public string Context()
    {
        var context = SaeaContext.Current;

        if (context == null) return "current-null";

        var forwardedValues = context.GetHeaderValues("X-Forwarded-For");

        return string.Join("|", new[]
        {
            context.GetHeader("X-Test") ?? "<null>",
            context.GetHeader("x-colon") ?? "<null>",
            context.GetHeader("origin") ?? "<null>",
            forwardedValues.Count == 0 ? "<none>" : string.Join(";", forwardedValues),
            context.GetClientIp(),
            context.GetHeader("X-Missing") ?? "<null>",
            context.GetHeaderValues("X-Missing").Count.ToString()
        });
    }

    /// <summary>
    /// 连续读取请求体文本两次并验证流位置复位，再读取字节数组与内存流。
    /// </summary>
    /// <returns>以竖线分隔的读取结果与位置</returns>
    [HttpPost("saeaadapter/body")]
    public async Task<string> Body()
    {
        var context = SaeaContext.Current!;

        var first = await context.GetRequestBodyTextAsync();
        var firstPosition = context.Request.Body?.Position ?? -1;

        var second = await context.GetRequestBodyTextAsync();
        var secondPosition = context.Request.Body?.Position ?? -1;

        var bytes = await context.GetRequestBodyBytesAsync();
        var bytesPosition = context.Request.Body?.Position ?? -1;

        using var stream = await context.GetRequestBodyAsync();
        var streamText = Encoding.UTF8.GetString(stream.ToArray());

        return string.Join("|", new[]
        {
            first,
            second,
            firstPosition.ToString(),
            secondPosition.ToString(),
            Encoding.UTF8.GetString(bytes),
            bytesPosition.ToString(),
            streamText
        });
    }

    /// <summary>
    /// 以最大 4 个字符读取请求体文本。
    /// </summary>
    /// <returns>截断后的文本与流位置</returns>
    [HttpPost("saeaadapter/bodytruncated")]
    public async Task<string> BodyTruncated()
    {
        var context = SaeaContext.Current!;

        var text = await context.GetRequestBodyTextAsync(4);
        var position = context.Request.Body?.Position ?? -1;

        return text + "|" + position;
    }

    /// <summary>
    /// 直接向可写响应体写入文本并返回空结果。
    /// </summary>
    /// <returns>空结果</returns>
    [HttpGet("saeaadapter/response/write")]
    public async Task<ActionResult> ResponseWrite()
    {
        var context = SaeaContext.Current!;

        context.Response.Status = HttpStatusCode.OK;
        context.Response.ContentType = "text/plain; charset=utf-8";

        await context.WriteResponseAsync("saea-response-ok");

        return Empty();
    }

    /// <summary>
    /// 在动作开始阶段读取 HasStarted。
    /// </summary>
    /// <returns>false 或 true 文本</returns>
    [HttpGet("saeaadapter/response/started")]
    public string ResponseStarted()
    {
        return SaeaContext.Current!.HasStarted() ? "true" : "false";
    }

    /// <summary>
    /// 以自定义包装流设置响应体并返回普通内容结果。
    /// </summary>
    /// <returns>普通内容结果</returns>
    [HttpGet("saeaadapter/response/setbody")]
    public ActionResult ResponseSetBody()
    {
        var context = SaeaContext.Current!;

        var recorder = new RecordingStream(context.GetResponseBody());

        LastRecording = recorder;

        context.SetResponseBody(recorder);

        return Content("wrapped-response");
    }

    /// <summary>
    /// 验证 SetResponseBody 传入 null 时抛出 ArgumentNullException。
    /// </summary>
    /// <returns>异常类型标记文本</returns>
    [HttpGet("saeaadapter/response/setbodynull")]
    public string ResponseSetBodyNull()
    {
        var context = SaeaContext.Current!;

        try
        {
            context.SetResponseBody(null!);

            return "no-exception";
        }
        catch (ArgumentNullException)
        {
            return "argument-null";
        }
    }

    /// <summary>
    /// 写入单个测试 Cookie。
    /// </summary>
    /// <returns>固定文本</returns>
    [HttpGet("saeaadapter/cookie/set")]
    public string CookieSet()
    {
        SaeaContext.Current!.AppendCookie("luban_cookie", "cookie-value", httpOnly: true, sameSite: "Lax");

        return "cookie-set";
    }

    /// <summary>
    /// 在同一次响应中写入两个 Cookie。
    /// </summary>
    /// <returns>固定文本</returns>
    [HttpGet("saeaadapter/cookie/setmulti")]
    public string CookieSetMulti()
    {
        var context = SaeaContext.Current!;

        context.AppendCookie("luban_a", "1");
        context.AppendCookie("luban_b", "2", path: "/saeaadapter");

        return "cookie-multi";
    }

    /// <summary>
    /// 读取测试 Cookie。
    /// </summary>
    /// <returns>Cookie 值；不存在时为 &lt;null&gt;</returns>
    [HttpGet("saeaadapter/cookie/get")]
    public string CookieGet()
    {
        return SaeaContext.Current!.GetCookie("luban_cookie") ?? "<null>";
    }

    /// <summary>
    /// 删除测试 Cookie。
    /// </summary>
    /// <returns>固定文本</returns>
    [HttpGet("saeaadapter/cookie/delete")]
    public string CookieDelete()
    {
        SaeaContext.Current!.DeleteCookie("luban_cookie");

        return "cookie-deleted";
    }
}
