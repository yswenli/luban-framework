/****************************************************************************
*Copyright @ yswenli All Rights Reserved.
*CLR版本： .net10.0
*机器名称：WALLE
*公司名称：Walle
*命名空间：LuBan.AIAgent.Abstractions
*文件名： ToolSecurityReview
*版本号：V1.0.0.0
*唯一标识：新建
*当前的用户域：WALLE
*创建人：yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/12/22
*描述：工具调用安全审查（弹确认框前的 LLM 预判）结论类型
*
*****************************************************************************/

namespace LuBan.AIAgent.Abstractions;

/// <summary>
/// 工具调用安全审查结论。
/// </summary>
public enum ToolSecurityVerdict
{
    /// <summary>不确定 / 未审查：走原有确认弹框（不带告警）。</summary>
    Unknown = 0,

    /// <summary>低风险：不弹框直接执行。</summary>
    Allow = 1,

    /// <summary>有风险：弹框并展示告警原因，由用户决定是否执行。</summary>
    Alert = 2
}

/// <summary>
/// 一次安全审查的结果。<see cref="ToolSecurityVerdict.Alert"/> 必须带非空 <see cref="Reason"/>，否则按 <see cref="ToolSecurityVerdict.Unknown"/> 处理。
/// </summary>
/// <param name="Verdict">审查结论。</param>
/// <param name="Reason">告警原因（告警时必填，用于宿主弹框展示）。</param>
public sealed record ToolSecurityReview(ToolSecurityVerdict Verdict, string? Reason = null);

/// <summary>
/// 随确认请求透传给宿主的告警信息（随 <c>tool.confirm</c> 帧与运行快照下发）。
/// </summary>
/// <param name="Reason">风险原因，由安全审查给出。</param>
public sealed record ToolSecurityAlert(string Reason);

/// <summary>
/// 随确认请求透传给宿主的中性提示信息：安全审查结论为 <see cref="ToolSecurityVerdict.Unknown"/>
/// 但模型给出了原因时使用。它不是风险告警（不改变按钮语义），仅在确认弹窗中以中性样式展示，
/// 解释「为什么审查没有自动放行」；随 <c>tool.confirm</c> 帧的 <c>notice</c> 字段与运行快照下发。
/// </summary>
/// <param name="Reason">未能自动确认的原因，由安全审查给出。</param>
public sealed record ToolSecurityNotice(string Reason);