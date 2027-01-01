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
*文件名： FileCapabilityWriter
*版本号： V1.0.0.0
*唯一标识：新建
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/12/30
*描述：能力资产文件写入实现（工作区 .luban-agent/skills|mcps），框架默认
*
*****************************************************************************/

namespace LuBan.AIAgent.Capabilities;

/// <summary>
/// 文件写入实现：技能写 <c>&lt;工作区&gt;/.luban-agent/skills/&lt;id&gt;/SKILL.md</c>，
/// MCP 写 <c>&lt;工作区&gt;/.luban-agent/mcps/&lt;name&gt;.json</c>。
/// </summary>
/// <remarks>
/// 与重构前 <see cref="Tools.SkillManage.SkillManageToolGroup"/> /
/// <see cref="Tools.McpManage.McpManageToolGroup"/> 的落盘格式一致：
/// 写入后即时刷新本会话注册表，并调用 <see cref="IAgentReloadTrigger.RequestReload"/> 标记下一轮重载。
/// <c>overwrite=false</c> 时目标已存在直接失败（由实现兜底，工具组也会先查重）。
/// </remarks>
public sealed class FileCapabilityWriter : ICapabilityWriter
{
    private readonly SkillRegistry? _skillRegistry;
    private readonly MCPRegistry? _mcpRegistry;
    private readonly IAgentReloadTrigger? _reloadTrigger;

    /// <summary>
    /// 创建文件写入实现。
    /// </summary>
    /// <param name="skillRegistry">技能注册表（写入后即时刷新）；仅处理 MCP 时可为 null。</param>
    /// <param name="mcpRegistry">MCP 注册表（写入后即时刷新）；仅处理 Skill 时可为 null。</param>
    /// <param name="reloadTrigger">延迟重载触发器，可为 null。</param>
    public FileCapabilityWriter(
        SkillRegistry? skillRegistry = null,
        MCPRegistry? mcpRegistry = null,
        IAgentReloadTrigger? reloadTrigger = null)
    {
        _skillRegistry = skillRegistry;
        _mcpRegistry = mcpRegistry;
        _reloadTrigger = reloadTrigger;
    }

    /// <inheritdoc />
    public bool RequiresWorkspaceRoot => true;

    /// <inheritdoc />
    public async Task<ToolResult<string>> WriteSkillAsync(SkillWriteRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (_skillRegistry is null)
            return ToolResult.Fail<string>("当前宿主未启用 Skill 文件写入。");

        if (string.IsNullOrWhiteSpace(request.WorkspaceRoot))
            return ToolResult.Fail<string>("未获取到工作区根目录，无法写入 Skill。请传入 workspaceRoot，或确认宿主已设置工作区。");

        var skillDir = Path.Combine(request.WorkspaceRoot, ".luban-agent", "skills", request.Id);
        var skillFile = Path.Combine(skillDir, "SKILL.md");

        if (!request.Overwrite && File.Exists(skillFile))
            return ToolResult.Fail<string>($"Skill '{request.Id}' 已存在，需设置 overwrite=true 覆盖。");

        var sb = new StringBuilder();
        sb.AppendLine("---");
        sb.AppendLine($"name: {request.Name}");
        sb.AppendLine($"description: {request.Description}");
        sb.AppendLine("---");
        sb.AppendLine();
        sb.AppendLine(request.Content.Trim());

        try
        {
            ct.ThrowIfCancellationRequested();
            Directory.CreateDirectory(skillDir);
            await File.WriteAllTextAsync(skillFile, sb.ToString(), ct).ConfigureAwait(false);

            _skillRegistry.LoadFromWorkspace(request.WorkspaceRoot);
            _reloadTrigger?.RequestReload();

            return ToolResult.Ok(skillFile, $"Skill '{request.Id}' 已写入 {skillFile}");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return ToolResult.Fail<string>($"写入 Skill 失败: {ex.Message}");
        }
    }

    /// <inheritdoc />
    public Task<ToolResult<string>> DeleteSkillAsync(string id, string? workspaceRoot, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(workspaceRoot))
            return Task.FromResult(ToolResult.Fail<string>("未获取到工作区根目录，无法删除 Skill。请传入 workspaceRoot，或确认宿主已设置工作区。"));

        if (_skillRegistry is null)
            return Task.FromResult(ToolResult.Fail<string>("当前宿主未启用 Skill 文件写入。"));

        var skillDir = Path.Combine(workspaceRoot, ".luban-agent", "skills", id);
        if (!Directory.Exists(skillDir))
        {
            return Task.FromResult(ToolResult.Fail<string>(_skillRegistry.IsBuiltin(id)
                ? $"Skill '{id}' 为内置，不可删除。"
                : $"Skill '{id}' 不存在。"));
        }

        try
        {
            ct.ThrowIfCancellationRequested();
            Directory.Delete(skillDir, recursive: true);

            _skillRegistry.LoadFromWorkspace(workspaceRoot);
            _reloadTrigger?.RequestReload();

            return Task.FromResult(ToolResult.Ok(skillDir, $"Skill '{id}' 已删除。"));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return Task.FromResult(ToolResult.Fail<string>($"删除 Skill 失败: {ex.Message}"));
        }
    }

    /// <inheritdoc />
    public async Task<ToolResult<string>> WriteMcpServerAsync(
        McpServerConfig config, bool overwrite, string? workspaceRoot, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(config);

        if (_mcpRegistry is null)
            return ToolResult.Fail<string>("当前宿主未启用 MCP 文件写入。");

        if (string.IsNullOrWhiteSpace(workspaceRoot))
            return ToolResult.Fail<string>("未获取到工作区根目录，无法写入 MCP 配置。请传入 workspaceRoot，或确认宿主已设置工作区。");

        var mcpsDir = Path.Combine(workspaceRoot, ".luban-agent", "mcps");
        var configFile = Path.Combine(mcpsDir, $"{config.Name}.json");

        if (!overwrite && File.Exists(configFile))
            return ToolResult.Fail<string>($"MCP '{config.Name}' 已存在，需设置 overwrite=true 覆盖。");

        try
        {
            ct.ThrowIfCancellationRequested();
            Directory.CreateDirectory(mcpsDir);
            var json = JsonSerializer.Serialize(config, new JsonSerializerOptions { WriteIndented = true });
            await File.WriteAllTextAsync(configFile, json, ct).ConfigureAwait(false);

            _mcpRegistry.LoadFromWorkspace(workspaceRoot);
            _reloadTrigger?.RequestReload();

            return ToolResult.Ok(configFile, $"MCP '{config.Name}' 配置已写入 {configFile}");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return ToolResult.Fail<string>($"写入 MCP 配置失败: {ex.Message}");
        }
    }

    /// <inheritdoc />
    public Task<ToolResult<string>> DeleteMcpServerAsync(string name, string? workspaceRoot, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(workspaceRoot))
            return Task.FromResult(ToolResult.Fail<string>("未获取到工作区根目录，无法删除 MCP 配置。请传入 workspaceRoot，或确认宿主已设置工作区。"));

        if (_mcpRegistry is null)
            return Task.FromResult(ToolResult.Fail<string>("当前宿主未启用 MCP 文件写入。"));

        var configFile = Path.Combine(workspaceRoot, ".luban-agent", "mcps", $"{name}.json");
        if (!File.Exists(configFile))
            return Task.FromResult(ToolResult.Fail<string>($"MCP '{name}' 配置文件不存在。"));

        try
        {
            ct.ThrowIfCancellationRequested();
            File.Delete(configFile);

            _mcpRegistry.LoadFromWorkspace(workspaceRoot);
            _reloadTrigger?.RequestReload();

            return Task.FromResult(ToolResult.Ok(configFile, $"MCP '{name}' 已删除。"));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return Task.FromResult(ToolResult.Fail<string>($"删除 MCP 失败: {ex.Message}"));
        }
    }
}
