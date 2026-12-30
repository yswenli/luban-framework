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
*修改时间：2026/12/30 18:30:00
*修改人： yswenli
*版本号： v2026.12.29.2
*描述：迁移到 SAEA.Mvc 宿主、过滤器、结果与认证适配
*
*****************************************************************************/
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
        return resultContext.Result.GetResultLogText(LuBan.Web.SaeaAdapter.SaeaContext.GetRequestPath(resultContext.HttpContext));
    }

    /// <summary>
    /// 获取值
    /// </summary>
    /// <param name="actionResult"></param>
    /// <param name="path"></param>
    /// <returns></returns>
    public static string GetResultLogText(this IActionResult? actionResult, string path)
    {
        string result = "";
        try
        {
            if (actionResult != null)
            {
                if (actionResult is BadRequestObjectResult br)
                {
                    return $"请求发生异常,statuscode:{br.StatusCode},value:{SerializeUtil.Serialize(br.Value ?? "")}";
                }
                if (actionResult is FileResult fr)
                {
                    result = $"下载文件：{fr.FileName}";
                }
                else if (actionResult is ContentResult cr)
                {
                    result = cr.Content == null ? "" : Encoding.UTF8.GetString(cr.Content);
                }
                else if (actionResult is RedirectResult rr)
                {
                    result = $"跳转地址：{rr.Url}";
                }
                else if (actionResult is JsonResult jr)
                {
                    if (jr.Content != null && jr.Content.Length > 0)
                    {
                        var json = Encoding.UTF8.GetString(jr.Content);
                        result = json.Length <= MaxLogTextLength ? json : json[..MaxLogTextLength];
                    }
                }
                else if (actionResult is ObjectResult objData)
                {
                    if (objData.Value != null)
                    {
                        if (objData.Value is Stream || objData.Value is byte[])
                        {
                            result = "数据流";
                        }
                        else
                        {
                            result = SerializeUtil.Serialize(objData.Value);
                        }
                    }
                }
                else if (actionResult is ActionResult ar)
                {
                    if (ar.Content is { Length: > 0 })
                    {
                        var text = Encoding.UTF8.GetString(ar.Content);
                        result = text.Length <= MaxLogTextLength ? text : text[..MaxLogTextLength];
                    }
                }
                else
                {
                    result = SerializeUtil.Serialize(actionResult);
                }
            }
        }
        catch (Exception ex)
        {
            Logger.Warn($"序列化响应结果用于日志记录失败: {ex.Message}");
        }
        return result;
    }
}
