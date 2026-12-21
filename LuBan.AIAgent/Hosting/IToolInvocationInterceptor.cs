/****************************************************************************
  _           ____                ______                     __          __        _
 | |         |  _ \              |  ____|                    \ \        / /       | |
 | |    _   _| |_) | __ _ _ __   | |__ _ __ __ _ _ __ ___   __\ \  /\  / /__  _ __| | __
 | |   | | | |  _ < / _` | '_ \  |  __| '__/ _` | '_ ` _ \ / _ \ \/  \/ / _ \| '__| |/ /
 | |___| |_| | |_) | (_| | | | |_| |  | | | (_| | | | | | |  __/\  /\  / (_) | |  |   <
 |______\__,_|____/ \__,_|_| |_(_)_|  |_|  \__,_|_| |_| |_|\___| \/  \/ \___/|_|  |_|\_\
*Copyright @ yswenli All Rights Reserved.
*CLR版本： .net10.0
*命名空间：LuBan.AIAgent.Hosting
*文件名： IToolInvocationInterceptor
*描述：工具调用拦截器：在真实工具执行前给宿主一次短路机会（重复读取短路、幂等缓存等）
*
*****************************************************************************/

namespace LuBan.AIAgent.Hosting;

/// <summary>
/// 工具调用拦截结果：非 null 表示拦截器已给出结果，应直接返回给模型，跳过真实工具执行。
/// </summary>
/// <param name="Result">要返回给模型的工具结果（通常为 <c>ToolResult</c> 形态）。</param>
public sealed record ToolInterceptResult(object? Result);

/// <summary>
/// 工具调用拦截器：由宿主按作用域注册（DI 可解析多个），在 <see cref="LuBanAgentFactory"/> 的工具调用包装里
/// 于串行闸门和真实执行之前逐个询问；任一拦截器返回非 null 即短路。
/// </summary>
/// <remarks>
/// 拦截器必须快速、无副作用且绝不抛异常（框架按「忽略异常并放行」处理），
/// 只用于可证明等价的短路（如同一文件未变更时的重复 Read）。
/// </remarks>
public interface IToolInvocationInterceptor
{
    /// <summary>
    /// 尝试拦截本次工具调用。
    /// </summary>
    /// <param name="context">调用上下文（含工具元信息、实参与调用标识）。</param>
    /// <param name="ct">链接后的单次调用令牌。</param>
    /// <returns>返回非 null 表示直接使用该结果；返回 null 表示放行给真实工具。</returns>
    ValueTask<ToolInterceptResult?> TryInterceptAsync(FunctionInvocationContext context, CancellationToken ct);

    /// <summary>
    /// 真实工具执行返回后的回调（仅正常返回时调用，异常/取消不调用）。
    /// 默认空实现；拦截器可据此登记缓存，确保只登记真实执行过的结果。
    /// </summary>
    /// <param name="context">调用上下文。</param>
    /// <param name="result">真实工具返回的结果。</param>
    void OnInvoked(FunctionInvocationContext context, object? result)
    {
    }
}