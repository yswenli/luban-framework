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
*命名空间：LuBan.AIAgent.Orchestration.Models
*文件名： SubAgentSpec
*版本号： V1.0.0.0
*唯一标识：新建
*当前的用户域：WALLE
*创建人：yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/7/31
*描述：SubAgent 创建规格，由 TaskNode 映射而来
*
*****************************************************************************/
namespace LuBan.AIAgent.Orchestration.Models;

/// <summary>
/// SubAgent 创建规格，由 TaskNode 映射而来。
/// </summary>
public class SubAgentSpec
{
    /// <summary>
    /// 获取或设置节点标识。
    /// </summary>
    public string NodeId { get; set; } = "";

    /// <summary>
    /// 获取或设置执行 prompt（已注入前驱输出）。
    /// </summary>
    public string Prompt { get; set; } = "";

    /// <summary>
    /// 获取或设置角色名称。null 表示使用通用 SubAgent。
    /// </summary>
    public string? Role { get; set; }

    /// <summary>
    /// 获取或设置节点描述（对应 <c>TaskNode.Description</c>）。
    /// 仅用于确认 UI 标注来源，不参与任务执行。
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// 获取或设置启用的工具组。
    /// 当 Role 非空时，null 表示使用角色的 DefaultToolGroups；
    /// 当 Role 为空时，null 不再允许。
    /// </summary>
    public List<string>? ToolGroups { get; set; }

    /// <summary>
    /// 获取或设置使用的模型。
    /// </summary>
    public string? ModelName { get; set; }

    /// <summary>
    /// 获取或设置编排会话 ID（用于关联）。
    /// </summary>
    public string ParentSessionId { get; set; } = "";

    /// <summary>
    /// 获取或设置工作区根目录（由编排器显式传入）。
    /// 用于向子智能体注入路径上下文，避免其漏传 <c>rootPath</c>/<c>path</c> 等必填参数。
    /// null 表示未传入，此时子智能体提示词回退到当前进程工作目录。
    /// </summary>
    public string? WorkspaceRoot { get; set; }

    /// <summary>
    /// 获取或设置跨节点共享上下文（如长期记忆召回、规则注入文本）。
    /// 由调度器从 <see cref="TaskGraph.SharedContext"/> 透传，子智能体工厂会将其追加到系统提示词。
    /// null 表示无共享上下文。
    /// </summary>
    public string? SharedContext { get; set; }

    /// <summary>
    /// 获取或设置运行时填充的 SessionId。
    /// </summary>
    public string? SessionId { get; set; }
}
