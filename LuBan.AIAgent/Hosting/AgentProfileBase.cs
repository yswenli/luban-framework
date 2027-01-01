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
*文件名： AgentProfileBase
*版本号： V1.0.0.0
*唯一标识：7f036953-0000-460e-ab3e-a56445202d37
*当前的用户域：WALLE
*创建人：yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/7/31
*描述：Agent 配置抽象基类，定义不同类型 Agent 的系统提示词、工具组、检索模式及创建流程
*
*=================================================
*修改标记
*修改时间：2026/7/31
*修改人： yswenli
*版本号： V1.0.0.0
*描述：Agent 配置抽象基类，定义不同类型 Agent 的系统提示词、工具组、检索模式及创建流程
*
*****************************************************************************/

namespace LuBan.AIAgent.Hosting;

/// <summary>
/// Agent 配置抽象基类，定义不同类型 Agent 的系统提示词、工具组、检索模式及创建流程。
/// </summary>
/// <remarks>
/// 派生类通过重写 <see cref="SystemPrompt"/>、<see cref="ToolGroups"/>、<see cref="RetrievalMode"/>
/// 提供特定于 Agent 类型的配置。<see cref="CreateAgentAsync"/> 会在创建 Agent 前
/// 自动调用各注册表的 LoadFromWorkspace 加载工作区级组件。
/// </remarks>
public abstract class AgentProfileBase : IAgentProfile
{
    /// <summary>
    /// 系统提示词。
    /// </summary>
    public abstract string SystemPrompt { get; }

    /// <summary>
    /// 启用的工具组列表，null 表示启用全部工具。
    /// </summary>
    public abstract string[]? ToolGroups { get; }

    /// <summary>
    /// 检索模式：null 表示不使用检索；"auto" 表示自动检索注入（LLM Wiki 工作区使用）。
    /// </summary>
    public abstract string? RetrievalMode { get; }

    /// <summary>
    /// 构建运行期工具参数覆盖。派生类可重写以定制子参数（如 Headless、Shell、Timeout），
    /// null 表示使用框架内置默认值。
    /// </summary>
    protected virtual ToolGroupOptions BuildToolOptions() => new();

    /// <summary>
    /// 是否把工作区根目录的 AGENTS.md 注入系统提示词。默认关闭，普通工作区打开。
    /// </summary>
    protected virtual bool LoadWorkspaceAgentsMd => false;

    /// <summary>
    /// 是否从工作区文件加载技能 / 规则 / MCP。默认 <c>true</c>（框架既有语义）。
    /// 数据库型宿主覆盖为 <c>false</c>：每轮建 Agent 前改为从 config 读取器（数据表）重读，
    /// 从而让能力变更无需重启宿主、下一轮即生效。
    /// </summary>
    protected virtual bool LoadCapabilityFromFiles => true;

    /// <summary>
    /// 加载本轮能力资产。
    /// </summary>
    /// <param name="workspace">工作区描述。</param>
    /// <param name="skillRegistry">技能注册表。</param>
    /// <param name="ruleEngine">规则引擎。</param>
    /// <param name="mcpRegistry">MCP 注册表。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <remarks>
    /// 文件模式保持原顺序与语义；配置模式只刷新 config 桶（数据库 / 宿主注入），
    /// 不再扫描 <c>.luban-agent/{skills,rules,mcps}</c> 与用户级目录。
    /// </remarks>
    protected virtual Task LoadCapabilityAssetsAsync(
        WorkspaceDescriptor workspace,
        SkillRegistry skillRegistry,
        RuleEngine ruleEngine,
        MCPRegistry mcpRegistry,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (LoadCapabilityFromFiles)
        {
            skillRegistry.LoadFromWorkspace(workspace.RootPath);
            mcpRegistry.LoadFromWorkspace(workspace.RootPath);
            ruleEngine.LoadFromWorkspace(workspace.RootPath);
        }
        else
        {
            skillRegistry.LoadFromConfig();
            mcpRegistry.LoadFromConfig();
            ruleEngine.LoadFromConfig();
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// 是否把配置的人设（<c>LuBanAgent:SystemPrompt</c>）作为前缀放在默认人设之前。
    /// 默认关闭：知识库等带硬约束的 Profile 不能被通用配置顶掉；普通工作区显式打开。
    /// </summary>
    /// <remarks>
    /// 开启后 <see cref="BuildFullPrompt"/> 的基段为「配置前缀 + 默认人设」；本轮显式
    /// <see cref="AgentBuildOverrides.SystemPrompt"/> 仍整体覆盖两者，保证按轮人设（桌宠 / 待办收尾 / Agent 角色）优先。
    /// </remarks>
    protected virtual bool PrependConfiguredSystemPrompt => false;

    /// <summary>
    /// 宿主注入的配置人设前缀（<c>LuBanAgent:SystemPrompt</c>）。
    /// 由 <see cref="Hosting.AgentHost"/> 在构建前从 <c>IOptions&lt;LuBanAgentOptions&gt;</c> 写入；
    /// null 或空白时视为未配置。
    /// </summary>
    public string? ConfiguredSystemPrompt { get; set; }

    /// <summary>
    /// AGENTS.md 注入系统提示词时的字符上限（默认 20000，&lt;=0 表示不限）。
    /// </summary>
    /// <remarks>
    /// 超限时只注入开头 + 标题大纲，细节让模型按需 Read：规约常驻前缀，越长越贵。
    /// </remarks>
    protected virtual int WorkspaceAgentsMdMaxChars => WorkspaceAgentsMd.DefaultPromptMaxChars;

    /// <summary>
    /// 创建 Agent 实例。先加载工作区级别的组件（Skills/MCPs/Rules），再通过工厂创建 Agent。
    /// </summary>
    /// <remarks>
    /// 工作区组件加载遵循三级优先级：工作区文件 > 硬编码 > config.json。
    /// 每次创建 Agent 都会调用加载方法，确保工作区切换后组件列表正确更新。
    /// </remarks>
    /// <param name="factory">Agent 工厂</param>
    /// <param name="modelName">模型名称，格式 "provider:model"</param>
    /// <param name="workspace">工作区信息</param>
    /// <param name="ruleEngine">规则引擎</param>
    /// <param name="pluginRegistry">工具插件注册表</param>
    /// <param name="skillRegistry">Skill 注册表</param>
    /// <param name="mcpRegistry">MCP 注册表</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <param name="overrides">本轮构建覆盖项（人设 / 工具开关）；null 表示不覆盖。</param>
    /// <returns>LuBanAgent 实例</returns>
    public virtual async Task<LuBanAgent> CreateAgentAsync(
        ILuBanAgentFactory factory,
        string modelName,
        WorkspaceDescriptor workspace,
        RuleEngine ruleEngine,
        ToolPluginRegistry pluginRegistry,
        SkillRegistry skillRegistry,
        MCPRegistry mcpRegistry,
        CancellationToken cancellationToken = default,
        AgentBuildOverrides? overrides = null)
    {
        // 加载能力资产：默认按工作区文件（三级优先级：工作区文件 > 硬编码 > config.json），
        // 数据库型宿主覆盖 LoadCapabilityFromFiles=false 后改为每轮读 config（表）并跳过文件扫描。
        await LoadCapabilityAssetsAsync(workspace, skillRegistry, ruleEngine, mcpRegistry, cancellationToken)
            .ConfigureAwait(false);

        // 连接所有外部 MCP（跳过内置）
        await mcpRegistry.ConnectAllAsync(cancellationToken);

        var enableTools = overrides?.EnableTools ?? true;

        // 将工作区上下文注入系统提示词
        var fullPrompt = BuildFullPrompt(workspace, ruleEngine, overrides);

        return await factory.CreateAsync(
            modelName: modelName,
            systemPrompt: fullPrompt,
            // 空数组 = 一个组都不选（ToolPluginRegistry.GetPlugins 的既有语义）
            toolGroups: enableTools ? ToolGroups : [],
            retrievalMode: RetrievalMode,
            useSessionHistory: true,
            toolsOptions: ResolveToolOptions(overrides));
    }

    /// <summary>
    /// 按本轮覆盖项解析工具参数。禁用工具时同时压掉 Skill 目录注入，
    /// 否则系统提示词仍会教模型去调一个看不见的工具。
    /// </summary>
    /// <param name="overrides">本轮构建覆盖项。</param>
    /// <returns>工具参数。</returns>
    protected ToolGroupOptions ResolveToolOptions(AgentBuildOverrides? overrides)
    {
        var options = BuildToolOptions();
        if (overrides is { EnableTools: false })
            options.Skill.CatalogEnabled = false;
        return options;
    }

    /// <summary>
    /// 解析本轮人设基段：本轮覆盖 &gt; 配置前缀 + 默认人设（Profile 开启时）&gt; 默认人设。
    /// </summary>
    /// <param name="overrides">本轮构建覆盖项；<c>SystemPrompt</c> 非空时整体替换。</param>
    /// <returns>人设基段。</returns>
    private string BuildBasePrompt(AgentBuildOverrides? overrides)
    {
        if (!string.IsNullOrWhiteSpace(overrides?.SystemPrompt)) return overrides.SystemPrompt!;
        if (PrependConfiguredSystemPrompt && !string.IsNullOrWhiteSpace(ConfiguredSystemPrompt))
            return $"{ConfiguredSystemPrompt}\n\n{SystemPrompt}";
        return SystemPrompt;
    }

    /// <summary>
    /// 构建包含工作区上下文的完整系统提示词。
    /// </summary>
    /// <param name="workspace">工作区信息。</param>
    /// <param name="ruleEngine">规则引擎。</param>
    /// <param name="overrides">本轮构建覆盖项；<c>SystemPrompt</c> 非空时替换默认人设（同时压掉配置前缀）。</param>
    /// <returns>完整系统提示词。</returns>
    protected string BuildFullPrompt(
        WorkspaceDescriptor workspace,
        LuBan.AIAgent.Rules.RuleEngine ruleEngine,
        AgentBuildOverrides? overrides = null)
    {
        var enableTools = overrides?.EnableTools ?? true;
        var sb = new System.Text.StringBuilder(BuildBasePrompt(overrides));
        sb.AppendLine();
        sb.AppendLine();
        sb.AppendLine("## 当前工作区");
        sb.AppendLine($"- 名称: {workspace.Name}");
        sb.AppendLine($"- 根目录: {workspace.RootPath}");
        sb.AppendLine($"- 类型: {workspace.Type}");
        sb.AppendLine();

        if (enableTools)
        {
            sb.AppendLine("## 路径使用说明");
            sb.AppendLine("- 文件读写/列目录时，rootPath、path 参数请使用工作区根目录的绝对路径，或使用 \".\"（已设置为根目录）");
            sb.AppendLine("- 搜索内容用 Grep，必须缩小范围：显式给 rootPath（具体模块/目录，不要只给工作区根或 \".\"）或 filePattern（如 *.cs、src/**/*.ts）；两者都没有的全库检索会被拒绝，列文件用 LS/Glob");
            sb.AppendLine("- 示例: Grep(rootPath=\"src\", filePattern=\"*.cs\", pattern=\"关键字\")");
            sb.AppendLine($"- 示例: Grep(rootPath=\"{workspace.RootPath}\", filePattern=\"*.cs\", pattern=\"关键字\")");
            sb.AppendLine("- 示例: LS(path=\".\") 或 LS(path=\"" + workspace.RootPath + "\")");
            sb.AppendLine("- 读取文本用 Read（大文件可传 offset/limit 分页）；表格文件（.xlsx/.csv/.tsv）用 ReadSpreadsheet；二进制文件不要用 Read");
            sb.AppendLine();
            sb.AppendLine("## 临时文件管理");
            sb.AppendLine("- 临时文件（脚本、截图、中间产物）统一存放于工作区的 `.luban-agent/temp/` 目录");
            sb.AppendLine($"- 示例: Write(path=\".luban-agent/temp/script.py\", content=\"...\")");
            sb.AppendLine($"- 示例: Screenshot(path=\".luban-agent/temp/screenshot.png\")");
            sb.AppendLine("- 临时目录会自动创建，无需手动创建");
            sb.AppendLine("- 使用相对路径 `.luban-agent/temp/` 或绝对路径结合工作区根目录");
            sb.AppendLine();
            sb.AppendLine("## 长期记忆");
            sb.AppendLine("- 使用保存记忆工具（MemorySave）把值得长期记住的信息写入记忆库，后续对话会自动召回");
            sb.AppendLine("- 适合保存：用户偏好与习惯、明确的项目决策与约束、用户显式要求\"记住\"的内容");
            sb.AppendLine("- 不要保存：闲聊客套、一次性上下文、可从代码或文档直接获得的事实");
            sb.AppendLine("- category 用简短英文小写（如 fact、preference、todo、project）；跨工作区通用的用 global");
        }

        if (ruleEngine.GetRule("base-behavior") is LuBan.AIAgent.Rules.IContentRule contentRule
            && !string.IsNullOrWhiteSpace(contentRule.Content))
        {
            sb.AppendLine();
            sb.AppendLine();
            sb.AppendLine("## 基础行为规则");
            sb.AppendLine(contentRule.Content);
        }

        if (LoadWorkspaceAgentsMd && !string.IsNullOrWhiteSpace(workspace.RootPath))
        {
            try
            {
                var agentsMdPath = Path.Combine(workspace.RootPath, WorkspaceAgentsMd.FileName);
                var content = File.ReadAllText(agentsMdPath);
                if (!string.IsNullOrWhiteSpace(content))
                {
                    sb.AppendLine();
                    sb.AppendLine();
                    sb.AppendLine("## 工作区规约 (AGENTS.md)");
                    sb.AppendLine(WorkspaceAgentsMd.ComposeForPrompt(content, WorkspaceAgentsMdMaxChars));
                }
            }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
            {
                // 没有规约文件是正常状态，不向系统提示词追加内容
            }
            catch (Exception ex) when (WorkspaceAgentsMd.IsReadError(ex))
            {
                throw new InvalidOperationException(
                    $"读取工作区 AGENTS.md 失败: {workspace.RootPath}", ex);
            }
        }

        return sb.ToString();
    }
}