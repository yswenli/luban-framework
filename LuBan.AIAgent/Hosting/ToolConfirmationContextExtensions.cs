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
*命名空间：LuBan.AIAgent.Hosting
*文件名： ToolConfirmationContextExtensions
*版本号： V1.0.0.0
*唯一标识：ec01003a-4b8b-4dd2-ac7c-c81e892bfdff
*当前的用户域：WALLE
*创建人：yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/10/26
*描述：每轮对话的确认上下文装配扩展
*
*****************************************************************************/
using LuBan.AIAgent.Abstractions;

namespace LuBan.AIAgent.Hosting;

/// <summary>
/// <see cref="ToolConfirmationContext"/> 的每轮装配扩展。
/// </summary>
public static class ToolConfirmationContextExtensions
{
    /// <summary>
    /// 为一轮对话装配确认上下文。
    /// 权限模式的实际策略由框架 ToolConfirmationService 统一分发：
    /// Bypass 全部放行、Plan 只记录计划项且不执行、AcceptEdits 放行编辑类、Default 逐项确认。
    /// 因此确认回调可无条件传入，无需宿主按模式提前省略。
    /// </summary>
    /// <param name="context">DI 单例确认上下文。</param>
    /// <param name="mode">本轮权限模式。</param>
    /// <param name="cancellationToken">取消令牌（Esc 中断时拒绝后续工具调用）。</param>
    /// <param name="confirmCallback">确认回调；仅在需要人工确认时被框架调用，返回用户的三态/授权选择。</param>
    /// <param name="sessionContext">会话上下文；提供时以该会话的 EffectiveRoot/AllowedRoots 做会话级路径检查（含 worktree）。</param>
    /// <param name="onPlannedAction">Plan 模式计划项回调，宿主用于收集或即时展示。</param>
    /// <param name="onUserDenied">用户明确拒绝工具调用时的回调；宿主应在此取消本轮令牌以终止对话（非 Esc 取消才会触发；子智能体作用域内的拒绝不触发，只让该工具/节点失败）。</param>
    /// <param name="policyGuard">宿主工具访问策略（硬闸门）：拒绝优先于模式与免确认名单，放行只免除询问用户。</param>
    /// <param name="securityReviewer">弹确认框前的异步安全审查；null 表示不审查。</param>
    /// <remarks>
    /// 框架的 <see cref="ToolConfirmationContext.Callback"/> 为异步 <c>Func&lt;.., Task&lt;ConfirmResult&gt;&gt;</c>，
    /// 但两端宿主目前仍以阻塞方式等待 UI 确认（CLI 用 ManualResetEventSlim、GUI 同理），
    /// 故此处集中把同步回调包装成 Task，行为与升级前一致；
    /// 后续若要真正不占用 agent 线程，应把宿主确认改为 TaskCompletionSource 再直接传异步回调。
    /// </remarks>
    public static void ConfigureForTurn(
        this ToolConfirmationContext context,
        ToolPermissionMode mode,
        CancellationToken cancellationToken,
        Func<string, IReadOnlyDictionary<string, object?>, ConfirmResult>? confirmCallback,
        ISessionContext? sessionContext = null,
        Action<string, IReadOnlyDictionary<string, object?>>? onPlannedAction = null,
        Action<string, IReadOnlyDictionary<string, object?>>? onUserDenied = null,
        Func<string, IReadOnlyDictionary<string, object?>, ConfirmResult?>? policyGuard = null,
        Func<string, IReadOnlyDictionary<string, object?>, CancellationToken, Task<ToolSecurityReview?>>? securityReviewer = null)
    {
        context.Mode = mode;
        context.CancellationToken = cancellationToken;
        // 方法组不能配合 ?. 使用（CS8978），故用显式三元；无会话上下文时不设检查器。
        context.WorkspacePathChecker = sessionContext is null ? null : sessionContext.IsWithinEffectiveRoot;
        context.PolicyGuard = policyGuard;
        context.SecurityReviewer = securityReviewer;
        context.Callback = confirmCallback is null
            ? null
            : (toolName, args) => Task.FromResult(confirmCallback(toolName, args));
        context.OnPlannedAction = onPlannedAction;
        context.OnUserDenied = onUserDenied;
    }

    /// <summary>
    /// 异步版本的回合装配：<see cref="ToolConfirmationContext.Callback"/> 直接接收异步回调，
    /// 不经过 <c>Task.FromResult</c> 包装，避免确认期间占用 agent 线程。
    /// </summary>
    /// <param name="context">DI 单例确认上下文。</param>
    /// <param name="mode">本轮权限模式。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <param name="confirmCallback">异步确认回调。</param>
    /// <param name="sessionContext">会话上下文；提供时做会话级路径检查。</param>
    /// <param name="onPlannedAction">Plan 模式计划项回调。</param>
    /// <param name="onUserDenied">用户明确拒绝工具调用时的回调；宿主应在此取消本轮令牌（子智能体作用域内的拒绝不触发）。</param>
    /// <param name="askCallback">用户交互提问回调（<c>AskUserQuestion</c> 工具）；null 表示宿主无交互通道。</param>
    /// <param name="policyGuard">宿主工具访问策略（硬闸门）：拒绝优先于模式与免确认名单，放行只免除询问用户。</param>
    /// <param name="securityReviewer">弹确认框前的异步安全审查；null 表示不审查。</param>
    /// <remarks>
    /// 有意不做同名重载：调用方传 <c>null</c> 字面量时会与同步版二义。
    /// </remarks>
    public static void ConfigureForTurnAsync(
        this ToolConfirmationContext context,
        ToolPermissionMode mode,
        CancellationToken cancellationToken,
        Func<string, IReadOnlyDictionary<string, object?>, CancellationToken, Task<ConfirmResult>>? confirmCallback,
        ISessionContext? sessionContext = null,
        Action<string, IReadOnlyDictionary<string, object?>>? onPlannedAction = null,
        Action<string, IReadOnlyDictionary<string, object?>>? onUserDenied = null,
        Func<IReadOnlyList<UserQuestion>, CancellationToken, Task<UserQuestionResult>>? askCallback = null,
        Func<string, IReadOnlyDictionary<string, object?>, ConfirmResult?>? policyGuard = null,
        Func<string, IReadOnlyDictionary<string, object?>, CancellationToken, Task<ToolSecurityReview?>>? securityReviewer = null)
    {
        context.Mode = mode;
        context.CancellationToken = cancellationToken;
        context.WorkspacePathChecker = sessionContext is null ? null : sessionContext.IsWithinEffectiveRoot;
        context.PolicyGuard = policyGuard;
        context.SecurityReviewer = securityReviewer;
        context.Callback = confirmCallback is null
            ? null
            : (toolName, args) => confirmCallback(
                toolName,
                args,
                ToolConfirmationContext.ResolveEffectiveCancellationToken(cancellationToken));
        context.OnPlannedAction = onPlannedAction;
        context.OnUserDenied = onUserDenied;
        context.AskQuestions = askCallback;
    }
}