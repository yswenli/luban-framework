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
*Author：yswenli
*命名空间：LuBan.Web.Core.AspNetCore
*文件名： ApiResultConvertion
*版本号： V1.0.0.0
*唯一标识：261f9445-8d20-4bf0-b701-3782ef66a8fb
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2024/8/1 17:33:17
*描述：接口返回值统一处理转换
*
*=================================================
*修改标记
*修改时间：2026/12/31 12:00:00
*修改人： yswenli
*版本号： v2026.12.29.2
*描述：JsonResult 分支对对象结果执行 UrlUpdateHelper 刷新并重新序列化，保留状态码与内容类型
*
*****************************************************************************/
namespace LuBan.Web.Core.AspNetCore;

/// <summary>
/// 接口返回值统一处理转换
/// </summary>
public static class ApiResultConvertion
{
    /// <summary>
    /// 转换返回的格式
    /// </summary>
    /// <param name="context"></param>
    /// <returns></returns>
    public static async Task<ActionResult?> ConvertToUnifiedResult(this ActionExecutedContext? context)
    {
        if (context == null) return null;
        ActionResult result = new EmptyResult();
        var declaredReturnType = UnwrapReturnType(context.ActionDescriptor?.Action?.ReturnType);
        var noApiResultConvert = context.ActionDescriptor != null && HasNoApiResultConvertAttribute(context.ActionDescriptor);

        //空值处理
        if (context.Result == null || context.Result is EmptyResult)
        {
            result = new EmptyResult();
        }
        // SAEA ObjectResult：来自 Ok/StatusCode/BadRequest 等显式结果
        else if (context.Result is ObjectResult objectResult)
        {
            var value = objectResult.Value;
            var statusCode = (HttpStatusCode)(objectResult.StatusCode ?? 200);
            if (value is Result)
            {
                await UrlUpdateHelper.UpdateUrlsAsync(value);
                result = new JsonResult(value)
                {
                    Status = statusCode
                };
            }
            else if (value is Stream stream)
            {
                result = new FileStreamResult(stream, "application/octet-stream");
            }
            else if (value is byte[] bytes)
            {
                result = new FileContentResult(bytes, "application/octet-stream");
            }
            else if (noApiResultConvert || (value != null && value.GetCustomAttribute<NoApiResultConvertAttribute>() != null))
            {
                result = new JsonResult(value)
                {
                    Status = statusCode
                };
            }
            else
            {
                if (value != null)
                {
                    await UrlUpdateHelper.UpdateUrlsAsync(value);
                }
                result = new JsonResult(new Success(value))
                {
                    Status = statusCode
                };
            }
        }
        // SAEA 纯文本处理
        else if (context.Result is ContentResult contentResult)
        {
            if (contentResult.ContentType.IsNullOrEmpty())
            {
                contentResult.ContentType = "text/plain; charset=utf-8";
            }
            // 保留显式状态码（如授权/异常结果），默认值本身即 200
            result = contentResult;
        }
        // SAEA JsonResult：ActionInvoker 会把普通对象/字符串之外的返回值提前序列化为 JsonResult，
        // 这里按方法声明返回类型还原旧语义
        else if (context.Result is JsonResult jsonResult)
        {
            jsonResult.ContentType = "application/json; charset=utf-8";
            // 保留已有状态码：StatusCode/BadRequest 等转换后的 JsonResult 不能被二次包装重置为 200
            var isExplicitResultType = declaredReturnType == typeof(JsonResult) || IsActionResultReturnType(declaredReturnType);

            // ActionInvoker 会把普通对象/Result 返回值提前序列化为 JsonResult 并保留原始 Value；
            // 显式返回 JsonResult/IActionResult 时保持调用方结果语义，不刷新其值
            if (!isExplicitResultType && jsonResult.Value != null)
            {
                await UrlUpdateHelper.UpdateUrlsAsync(jsonResult.Value);
                var encoding = jsonResult.ContentEncoding ?? Encoding.UTF8;
                jsonResult.Content = encoding.GetBytes(MvcJson.Serialize(jsonResult.Value));
            }

            if (isExplicitResultType)
            {
                result = jsonResult;
            }
            else if (IsResultReturnType(declaredReturnType))
            {
                // LuBan Result 家族本身即统一结构，直接透传并保留状态码
                result = jsonResult;
            }
            else if (noApiResultConvert)
            {
                result = jsonResult;
            }
            else
            {
                var json = jsonResult.Content == null ? string.Empty : Encoding.UTF8.GetString(jsonResult.Content);
                if (LooksLikeApiResult(json))
                {
                    result = jsonResult;
                }
                else
                {
                    var raw = ParseJsonValue(json);
                    result = new JsonResult(new Success(raw))
                    {
                        Status = jsonResult.Status,
                        ContentType = jsonResult.ContentType
                    };
                }
            }
        }
        // 其它：重定向、文件、状态值等
        else
        {
            result = context.Result;
        }
        return result;
    }

    /// <summary>
    /// 解包 Task/ValueTask 得到实际返回类型
    /// </summary>
    /// <param name="returnType">方法声明返回类型</param>
    /// <returns>解包后的返回类型</returns>
    private static Type UnwrapReturnType(Type? returnType)
    {
        if (returnType == null) return typeof(void);
        if (returnType.IsGenericType)
        {
            var definition = returnType.GetGenericTypeDefinition();
            if (definition == typeof(Task<>) || definition == typeof(ValueTask<>))
                return returnType.GetGenericArguments()[0];
        }
        return returnType;
    }

    /// <summary>
    /// 判断声明返回类型是否为 MVC 结果类型
    /// </summary>
    /// <param name="returnType">解包后的返回类型</param>
    /// <returns>属于 IActionResult/ActionResult 时返回 true</returns>
    private static bool IsActionResultReturnType(Type returnType)
    {
        return typeof(IActionResult).IsAssignableFrom(returnType) || typeof(ActionResult).IsAssignableFrom(returnType);
    }

    /// <summary>
    /// 判断声明返回类型是否为 LuBan 统一结果家族
    /// </summary>
    /// <param name="returnType">解包后的返回类型</param>
    /// <returns>属于 Result/ApiResult 家族时返回 true</returns>
    private static bool IsResultReturnType(Type returnType)
    {
        if (returnType == null) return false;
        if (typeof(Result).IsAssignableFrom(returnType)) return true;
        var current = returnType;
        while (current != null)
        {
            if (current.IsGenericType && current.GetGenericTypeDefinition() == typeof(ApiResult<>))
                return true;
            current = current.BaseType;
        }
        return false;
    }

    /// <summary>
    /// 判断动作或控制器是否标记不转换统一结果
    /// </summary>
    /// <param name="descriptor">动作描述符</param>
    /// <returns>标记不转换时返回 true</returns>
    private static bool HasNoApiResultConvertAttribute(ActionDescriptor descriptor)
    {
        if (descriptor?.EndpointMetadata == null) return false;
        return descriptor.EndpointMetadata.Any(q => q is NoApiResultConvertAttribute or NoApiResultConvertAtrribute);
    }

    /// <summary>
    /// 判断 JSON 正文是否已是 LuBan 统一结果结构
    /// </summary>
    /// <param name="json">JSON 正文</param>
    /// <returns>是 Result 结构时返回 true</returns>
    private static bool LooksLikeApiResult(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return false;
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object) return false;
            if (!document.RootElement.TryGetProperty("type", out var typeElement) || typeElement.ValueKind != JsonValueKind.String)
                return false;
            var type = typeElement.GetString();
            return string.Equals(type, "Success", StringComparison.Ordinal) || string.Equals(type, "Fail", StringComparison.Ordinal);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// 将已序列化 JSON 正文解析为可再次嵌入统一结果的 JsonElement
    /// </summary>
    /// <param name="json">JSON 正文</param>
    /// <returns>JsonElement；正文为空时返回 null</returns>
    private static object? ParseJsonValue(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.Clone();
        }
        catch
        {
            return json;
        }
    }
}
