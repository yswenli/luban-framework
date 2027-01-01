/****************************************************************************
  _           ____                ______                     __          __        _
 | |         |  _ \              |  ____|                    \ \        / /       | |
 | |     _   _| |_) | __ _ _ __   | |__ _ __ __ _ _ __ ___   __\ \  /\  / /__  _ __| | __
 | |    | | | |  _ < / _` | '_ \  |  __| '__/ _` | '_ ` _ \ / _ \ \/  \/ / _ \| '__| |/ /
 | |___ | |_| | |_) | (_| | | | |_| |  | | | (_| | | | | | |  __/\  /\  / (_) | |  |   <
 |______\__,_|____/ \__,_|_| |_(_)_|  |_|  \__,_|_| |_| |_|\___| \/  \/ \___/|_|  |_|\_\

*Copyright @ yswenli All Rights Reserved.
*CLR版本： .net10.0
*机器名称：WALLE
*公司名称：Walle
*命名空间：LuBan.AIAgent.Capabilities
*文件名： ICapabilityWriter
*版本号： V1.0.0.0
*唯一标识：新建
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/12/30
*描述：能力资产写入接缝（技能 / MCP）：默认写文件，宿主可替换为数据库实现
*
*****************************************************************************/

namespace LuBan.AIAgent.Capabilities;

/// <summary>
/// 能力资产写入接缝。
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Tools.SkillManage.SkillManageToolGroup"/> / <see cref="Tools.McpManage.McpManageToolGroup"/>
/// 只做参数校验与用户确认，落点由本接口决定：框架默认 <see cref="FileCapabilityWriter"/> 写工作区文件，
/// 宿主可替换为数据库实现，从而复用同一套工具、同一套确认流程。
/// </para>
/// <para>
/// 写入成功后由实现负责刷新本会话注册表并触发延迟重载；工具组不再重复处理。
/// </para>
/// </remarks>
public interface ICapabilityWriter
{
    /// <summary>
    /// 是否依赖工作区根目录与文件路径。数据库实现返回 <c>false</c>（没有工作区也能写）。
    /// </summary>
    bool RequiresWorkspaceRoot { get; }

    /// <summary>
    /// 创建或覆盖 Skill。
    /// </summary>
    /// <param name="request">已通过参数校验的写入请求。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>成功时返回写入位置描述。</returns>
    Task<ToolResult<string>> WriteSkillAsync(SkillWriteRequest request, CancellationToken ct = default);

    /// <summary>
    /// 删除 Skill。
    /// </summary>
    /// <param name="id">Skill Id。</param>
    /// <param name="workspaceRoot">工作区根目录；数据库实现可忽略。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>成功时返回被删除的条目。</returns>
    Task<ToolResult<string>> DeleteSkillAsync(string id, string? workspaceRoot, CancellationToken ct = default);

    /// <summary>
    /// 创建或覆盖 MCP 服务器。
    /// </summary>
    /// <param name="config">配置（已通过参数校验与安全校验）。</param>
    /// <param name="overwrite">是否允许覆盖同名条目。</param>
    /// <param name="workspaceRoot">工作区根目录；数据库实现可忽略。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>成功时返回写入位置描述。</returns>
    Task<ToolResult<string>> WriteMcpServerAsync(
        McpServerConfig config, bool overwrite, string? workspaceRoot, CancellationToken ct = default);

    /// <summary>
    /// 删除 MCP 服务器。
    /// </summary>
    /// <param name="name">服务器名称。</param>
    /// <param name="workspaceRoot">工作区根目录；数据库实现可忽略。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>成功时返回被删除的条目。</returns>
    Task<ToolResult<string>> DeleteMcpServerAsync(string name, string? workspaceRoot, CancellationToken ct = default);
}

/// <summary>
/// Skill 写入请求。
/// </summary>
public sealed class SkillWriteRequest
{
    /// <summary>Skill Id（已校验：小写字母/数字/下划线/中划线）。</summary>
    public string Id { get; init; } = "";

    /// <summary>Skill 名称（frontmatter name，已清洗换行与冒号）。</summary>
    public string Name { get; init; } = "";

    /// <summary>Skill 描述（frontmatter description，已清洗）。</summary>
    public string Description { get; init; } = "";

    /// <summary>SKILL.md 正文（不含 frontmatter）。</summary>
    public string Content { get; init; } = "";

    /// <summary>工作区根目录；<see cref="ICapabilityWriter.RequiresWorkspaceRoot"/> 为 false 时可为 null。</summary>
    public string? WorkspaceRoot { get; init; }

    /// <summary>是否覆盖同名 Skill。</summary>
    public bool Overwrite { get; init; }
}
