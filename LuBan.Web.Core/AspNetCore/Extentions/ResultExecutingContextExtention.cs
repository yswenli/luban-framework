/****************************************************************************
  _           ____                ______                     __          __        _
 | |         |  _ \              |  ____|                    \ \        / /       | |
 | |    _   _| |_) | __ _ _ __   | |__ _ __ __ _ _ __ ___   __\ \  /\  / /__  _ __| | __
 | |   | | | |  _ < / _` | '_ \  |  __| '__/ _` | '_ ` _ \ / _ \ \/  \/ / _ \| '__| |/ /
 | |___| |_| | |_) | (_| | | | |_| |  | | | (_| | | | | | |  __/\  /\  / (_) | |  |   <
 |______\__,_|____/ \__,_|_| |_(_)_|  |_|  \__,_|_| |_| |_|\___| \/  \/ \___/|_|  |_|\_\
*Copyright (c) YSWenli All Rights Reserved.
*CLR版本： .net10.0
*机器名称：WALLE
*Author：yswenli
*命名空间：LuBan.Web.Core.AspNetCore.Extentions
*文件名： ResultExecutingContextExtention
*版本号： V1.0.0.0
*唯一标识：3ae5bbe4-2f55-4b4c-81b3-a8b6dde806f7
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2025/12/4 17:28:13
*描述：当前执行上下文扩展
*
*=================================================
*修改标记
*修改时间：2026/12/31 14:00:00
*修改人： yswenli
*版本号： v2026.12.29.2
*描述：日志文本支持延迟流式 FileStreamResult 的 Length 与文件名，不读取正文
*
*****************************************************************************/
using SAEA.Http.Model;

namespace LuBan.Web.Core.AspNetCore.Extentions;

/// <summary>
/// 当前执行上下文扩展
/// </summary>
public static class ResultExecutingContextExtention
{
    /// <summary>
    /// 写入日志时结果内容的截断长度（字符数），避免超大响应体占满日志。
    /// </summary>
    private const int MaxLogTextLength = 10240;

    /// <summary>
    /// 获取值
    /// </summary>
    /// <param name="resultContext"></param>
    /// <returns></returns>
    public static string? GetResultLogText(this ResultExecutingContext resultContext)
    {
        return resultContext.Result.GetResultLogText(SaeaContext.GetRequestPath(resultContext.HttpContext));
    }

    /// <summary>
    /// 获取值
    /// </summary>
    /// <param name="actionResult"></param>
    /// <param name="path"></param>
    /// <returns></returns>
    public static string GetResultLogText(this IActionResult? actionResult, string path)
    {
        return GetResultLogTextCore(actionResult as IHttpResult, actionResult, path);
    }

    /// <summary>
    /// 获取最终处理结果的日志文本，供外层中间件读取 HttpContext.FinalResult 使用
    /// </summary>
    /// <param name="httpResult">最终处理结果</param>
    /// <param name="path">请求路径</param>
    /// <returns>响应日志文本；无正文时为空字符串</returns>
    public static string GetHttpResultLogText(this IHttpResult? httpResult, string path)
    {
        return GetResultLogTextCore(httpResult, httpResult as IActionResult, path);
    }

    /// <summary>
    /// 按结果类型生成日志文本，文件类结果只记录文件名与长度，不读取大体积正文
    /// </summary>
    /// <param name="httpResult">最终处理结果</param>
    /// <param name="actionResult">结果实现的 IActionResult 视图，可为空</param>
    /// <param name="path">请求路径</param>
    /// <returns>响应日志文本</returns>
    static string GetResultLogTextCore(IHttpResult? httpResult, IActionResult? actionResult, string path)
    {
        string result = "";
        try
        {
            if (httpResult != null)
            {
                if (httpResult is BadRequestObjectResult br)
                {
                    return $"请求发生异常,statuscode:{br.StatusCode},value:{SerializeUtil.Serialize(br.Value ?? "")}";
                }
                if (httpResult is SAEA.MVC.Results.FileStreamResult streamFileResult)
                {
                    var fileName = GetLogFileName(streamFileResult.FileName, path);
                    result = streamFileResult.Length.HasValue
                        ? $"下载文件：{fileName}，大小：{streamFileResult.Length.Value.ToString(CultureInfo.InvariantCulture)} bytes"
                        : $"下载文件：{fileName}（流式，大小未知）";
                }
                else if (httpResult is IFileResult fileResult)
                {
                    var fileName = GetLogFileName(httpResult is IAttachmentResult attachment ? attachment.FileName : null, path);
                    var length = fileResult.Content?.Length ?? 0;
                    result = $"下载文件：{fileName}，大小：{length} bytes";
                }
                else if (httpResult is SAEA.MVC.Results.BigDataResult bigDataResult)
                {
                    var fileName = GetLogFileName(bigDataResult.FileName, path);
                    result = $"下载文件：{fileName}（大数据流）";
                }
                else if (httpResult is IBigDataResult)
                {
                    result = $"下载文件：{GetLogFileName(null, path)}（大数据流）";
                }
                else if (httpResult is SAEA.MVC.Results.DataResult dataResult)
                {
                    var length = dataResult.Content?.Length ?? 0;
                    result = $"数据流：{GetLogFileName(null, path)}，大小：{length} bytes";
                }
                else if (httpResult is IEventStream)
                {
                    result = "[stream]";
                }
                else if (httpResult is ContentResult cr)
                {
                    result = cr.Content == null ? "" : Truncate(Encoding.UTF8.GetString(cr.Content));
                }
                else if (httpResult is RedirectResult rr)
                {
                    result = $"跳转地址：{rr.Url}";
                }
                else if (httpResult is JsonResult jr)
                {
                    if (jr.Content != null && jr.Content.Length > 0)
                    {
                        result = Truncate(Encoding.UTF8.GetString(jr.Content));
                    }
                }
                else if (httpResult is ObjectResult objData)
                {
                    if (objData.Value != null)
                    {
                        if (objData.Value is Stream || objData.Value is byte[])
                        {
                            result = "数据流";
                        }
                        else
                        {
                            result = Truncate(SerializeUtil.Serialize(objData.Value));
                        }
                    }
                }
                else if (httpResult is ActionResult ar)
                {
                    if (ar.Content is { Length: > 0 })
                    {
                        result = Truncate(Encoding.UTF8.GetString(ar.Content));
                    }
                }
                else if (actionResult != null)
                {
                    result = Truncate(SerializeUtil.Serialize(actionResult));
                }
                else if (httpResult.Content is { Length: > 0 })
                {
                    result = "[stream]";
                }
            }
            else if (actionResult != null)
            {
                result = Truncate(SerializeUtil.Serialize(actionResult));
            }
        }
        catch (Exception ex)
        {
            Logger.Warn($"序列化响应结果用于日志记录失败: {ex.Message}");
        }
        return result;
    }

    /// <summary>
    /// 截断日志文本到固定长度，避免超大响应占满日志
    /// </summary>
    /// <param name="text">原始文本</param>
    /// <returns>截断后的文本</returns>
    static string Truncate(string text)
    {
        return text.Length <= MaxLogTextLength ? text : text[..MaxLogTextLength];
    }

    /// <summary>
    /// 取日志中展示的文件名，结果未指定文件名时回退请求路径末段，仍为空时使用 [file]
    /// </summary>
    /// <param name="fileName">结果自带的下载文件名</param>
    /// <param name="path">请求路径</param>
    /// <returns>展示用文件名</returns>
    static string GetLogFileName(string? fileName, string path)
    {
        if (!string.IsNullOrWhiteSpace(fileName)) return fileName.Trim();
        try
        {
            var name = Path.GetFileName(path);
            if (!string.IsNullOrWhiteSpace(name)) return name;
        }
        catch
        {
        }
        return "[file]";
    }
}
