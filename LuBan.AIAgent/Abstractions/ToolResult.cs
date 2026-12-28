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
*命名空间：LuBan.AIAgent.Abstractions
*文件名： ToolResult
*版本号： V1.0.0.0
*唯一标识：a1b2c3d4-5e6f-7a8b-9c0d-1e2f3a4b5c6d
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/8/4
*描述：工具执行结果封装，支持 LLM 感知成功/失败状态与结构化数据
*
*=================================================
*修改标记
*修改时间：2026/8/4
*修改人： yswenli
*版本号： V1.0.0.0
*描述：工具执行结果封装
*
*****************************************************************************/
namespace LuBan.AIAgent.Abstractions;

/// <summary>
/// 工具执行结果基类，用于向 LLM 返回带成功/失败标志的结构化数据
/// </summary>
public class ToolResult
{
    /// <summary>
    /// 是否执行成功
    /// </summary>
    public bool IsSuccess { get; set; }

    /// <summary>
    /// 结果说明（成功时的提示，或失败时的错误信息）
    /// </summary>
    public string? Message { get; set; }

    /// <summary>
    /// 是否为用户主动取消（拒绝确认或按 ESC）。
    /// 为 true 时，AI 应停止重试同类操作，向用户说明情况后再决定下一步。
    /// </summary>
    public bool UserCancelled { get; set; }

    /// <summary>
    /// 是否为「运行中被用户停止」（宿主中止当前工具调用，不是确认阶段的拒绝）。
    /// 与 <see cref="UserCancelled"/> 同为 true，UI 据此区分「已拒绝」与「已停止」。
    /// </summary>
    public bool Stopped { get; set; }

    /// <summary>
    /// 是否为 Plan 模式下"已记录计划项、本次未执行"。
    /// 为 true 时，AI 不应重试该操作，也不要将其表述为用户拒绝，
    /// 而应继续完成剩余计划说明，等待用户确认后再执行。
    /// </summary>
    public bool Planned { get; set; }

    /// <summary>
    /// 创建一个成功结果
    /// </summary>
    public static ToolResult<T> Ok<T>(T data, string? message = null)
        => new() { IsSuccess = true, Data = data, Message = message };

    /// <summary>
    /// 创建一个失败结果
    /// </summary>
    public static ToolResult<T> Fail<T>(string message, T? data = default)
        => new() { IsSuccess = false, Message = message, Data = data };

    /// <summary>
    /// 创建一个用户取消的失败结果。
    /// Message 中明确包含停止重试指令，供 AI 遵循。
    /// </summary>
    public static ToolResult<T> Cancelled<T>()
        => new()
        {
            IsSuccess = false,
            UserCancelled = true,
            Message = "操作已被用户拒绝。请停止尝试同类操作，向用户说明情况，等待用户指示后再继续。"
        };

    /// <summary>
    /// 创建"运行中被用户停止"的失败结果。
    /// 用于宿主中止单个工具：回合不中断，模型据 Message 停止该次操作并说明情况。
    /// </summary>
    public static ToolResult<T> Stop<T>()
        => new()
        {
            IsSuccess = false,
            UserCancelled = true,
            Stopped = true,
            Message = "该工具已被用户停止执行。请先向用户说明已停止，不要自动重试同一次调用；"
                + "如需继续，改用其它方式或等待用户指示。"
        };

    /// <summary>
    /// 创建"子智能体全放行策略下需用户授权、已自动阻止"的失败结果。
    /// 仅用于 A2A 进程内执行器（<c>allowAll:true</c>，子智能体无 UI 可确认）自动拒绝的场景。
    /// 与 <see cref="Cancelled{T}"/> 区分：<b>不是用户拒绝</b>（UserCancelled=false）。
    /// </summary>
    public static ToolResult<T> SubAgentDenied<T>()
        => new()
        {
            IsSuccess = false,
            Message = "该操作需要用户授权，子智能体场景已自动阻止本次调用。"
                + "请改用无需人工确认的操作（如工作区内读写），或把该步骤交由主智能体直接执行。"
        };

    /// <summary>
    /// 按当前执行作用域生成拒绝结果：A2A 全放行子智能体作用域返回 <see cref="SubAgentDenied{T}"/>（自动阻止），
    /// 其余情形（主智能体，或已向用户弹确认的子智能体——拒绝即用户的真实选择）返回 <see cref="Cancelled{T}"/>。
    /// </summary>
    public static ToolResult<T> Denied<T>()
        => ToolConfirmationContext.IsSubAgentAllowAll ? SubAgentDenied<T>() : Cancelled<T>();

    /// <summary>
    /// 判断工具调用结果是否为“用户拒绝”。兼容两种形态：
    /// ① 工厂直传的原始 <see cref="ToolResult"/>；
    /// ② Microsoft.Extensions.AI 的 <c>AIFunctionFactory</c> 默认序列化后的 <see cref="JsonElement"/>
    ///    （camelCase <c>userCancelled</c>，兼容 PascalCase）。
    /// </summary>
    /// <param name="result"><c>FunctionResultContent.Result</c>。</param>
    /// <returns>用户拒绝返回 true。</returns>
    public static bool IsUserCancelled(object? result)
    {
        if (result is ToolResult toolResult)
            return toolResult.UserCancelled;

        if (result is JsonElement { ValueKind: JsonValueKind.Object } element)
        {
            if (element.TryGetProperty("userCancelled", out var camel) && camel.ValueKind == JsonValueKind.True)
                return true;
            if (element.TryGetProperty("UserCancelled", out var pascal) && pascal.ValueKind == JsonValueKind.True)
                return true;
        }

        return false;
    }

    /// <summary>
    /// 判断工具调用结果是否为「运行中被用户停止」（而非确认阶段被拒绝）。
    /// 兼容形态同 <see cref="IsUserCancelled"/>。
    /// </summary>
    /// <param name="result"><c>FunctionResultContent.Result</c>。</param>
    /// <returns>运行中被停止返回 true。</returns>
    public static bool IsStopped(object? result)
    {
        if (result is ToolResult toolResult)
            return toolResult.Stopped;

        if (result is JsonElement { ValueKind: JsonValueKind.Object } element)
        {
            if (element.TryGetProperty("stopped", out var camel) && camel.ValueKind == JsonValueKind.True)
                return true;
            if (element.TryGetProperty("Stopped", out var pascal) && pascal.ValueKind == JsonValueKind.True)
                return true;
        }

        return false;
    }

    /// <summary>
    /// 判断工具调用是否失败（业务失败，不含用户取消/拒绝），并取出失败文案。
    /// 兼容 <see cref="ToolResult"/> 原始形态与 AIFunctionFactory 序列化后的 <see cref="JsonElement"/>。
    /// </summary>
    /// <param name="result"><c>FunctionResultContent.Result</c>。</param>
    /// <param name="message">失败文案（可能为空）。</param>
    /// <returns>失败返回 true。</returns>
    public static bool IsFailure(object? result, out string? message)
    {
        message = null;
        switch (result)
        {
            case ToolResult toolResult:
                if (toolResult.IsSuccess) return false;
                message = toolResult.Message;
                return true;

            case JsonElement { ValueKind: JsonValueKind.Object } element:
            {
                var success = element.TryGetProperty("isSuccess", out var camelSuccess)
                    ? camelSuccess
                    : element.TryGetProperty("IsSuccess", out var pascalSuccess) ? pascalSuccess : default;
                if (success.ValueKind != JsonValueKind.False) return false;

                message = element.TryGetProperty("message", out var camelMessage) && camelMessage.ValueKind == JsonValueKind.String
                    ? camelMessage.GetString()
                    : element.TryGetProperty("Message", out var pascalMessage) && pascalMessage.ValueKind == JsonValueKind.String
                        ? pascalMessage.GetString()
                        : null;
                return true;
            }

            default:
                return false;
        }
    }

    /// <summary>
    /// 判断工具调用是否只是「Plan 模式已记录、未执行」。
    /// </summary>
    /// <param name="result"><c>FunctionResultContent.Result</c>。</param>
    /// <returns>是计划项返回 true。</returns>
    public static bool IsPlanned(object? result)
    {
        if (result is ToolResult toolResult)
            return toolResult.Planned;

        if (result is JsonElement { ValueKind: JsonValueKind.Object } element)
        {
            if (element.TryGetProperty("planned", out var camel) && camel.ValueKind == JsonValueKind.True)
                return true;
            if (element.TryGetProperty("Planned", out var pascal) && pascal.ValueKind == JsonValueKind.True)
                return true;
        }

        return false;
    }

    /// <summary>
    /// 创建 Plan 模式下的"已记录计划、未执行"结果。
    /// 与 <see cref="Cancelled{T}"/> 区分开，避免 AI 误以为用户拒绝了操作。
    /// </summary>
    public static ToolResult<T> Plan<T>()
        => new()
        {
            IsSuccess = false,
            Planned = true,
            Message = "当前处于 Plan 模式，该操作已被记录为计划项，本次未执行。"
                + "这不是用户拒绝。请不要重试该操作，继续说明剩余计划，等待用户确认后再执行。"
        };
}

/// <summary>
/// 工具执行结果，携带具体数据类型
/// </summary>
/// <typeparam name="T">携带的数据类型</typeparam>
public class ToolResult<T> : ToolResult
{
    /// <summary>
    /// 工具返回的实际数据
    /// </summary>
    public T? Data { get; set; }
}
