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
*命名空间：LuBan.AIAgent
*文件名： LuBanAgentExtensions
*版本号： V1.0.0.0
*唯一标识：5ecf6fa5-aa2a-4957-8be1-bddf447ca821
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2023/12/4 14:21:20
*描述：LuBan Agent 服务集合扩展
*
*=================================================
*修改标记
*修改时间：2023/12/4 14:21:20
*修改人： yswenli
*版本号： V1.0.0.0
*描述：LuBan Agent 服务集合扩展
*
*****************************************************************************/

namespace LuBan.AIAgent;

/// <summary>
/// LuBan Agent 服务集合扩展
/// </summary>
public static class LuBanAgentExtensions
{
    /// <summary>
    /// 添加 LuBan Agent 服务（不带默认 ChatClient）
    /// </summary>
    /// <param name="services">服务集合</param>
    /// <param name="configuration">配置</param>
    /// <returns>服务集合</returns>
    [RequiresUnreferencedCode("AddLuBanAgent loads external plugins via Assembly.Load and GetTypes, which is incompatible with Native AOT trimming.")]
    public static DiContainer AddLuBanAgent(
        this DiContainer services,
        IConfiguration configuration)
    {
        // 让所有经 DI 构造的服务都能拿到「当前解析上下文」的容器视图。
        // 必须是 Transient：单例服务拿根视图、Scoped 服务拿所在 scope 视图（等价于 MS.DI 原生注入的语义）。
        services.TryAddTransient<DiContainer>(sp => sp.AsDiContainer());

        services.Configure<LuBanAgentOptions>(configuration.GetSection("LuBanAgent"));

        // 注册工具插件（scoped：每会话一份，避免跨会话共享可变确认/根解析状态）
        services.AddScoped<ILuBanToolPlugin, Tools.Browser.BrowserToolPlugin>();
        services.AddScoped<ILuBanToolPlugin, Tools.FileSystem.FileSystemToolPlugin>();
        services.AddScoped<ILuBanToolPlugin, Tools.Script.ScriptToolPlugin>();
        services.AddScoped<ILuBanToolPlugin, Tools.Web.WebToolPlugin>();
        services.AddScoped<ILuBanToolPlugin, Tools.Git.GitToolPlugin>();
        services.AddScoped<ILuBanToolPlugin, Tools.Retrieval.RetrievalToolPlugin>();
        services.AddScoped<ILuBanToolPlugin, Tools.LocalMemory.LocalMemoryToolPlugin>();
        services.AddScoped<ILuBanToolPlugin, MCP.MCPToolPlugin>();

        services.AddScoped<ILuBanToolPlugin, Tools.Context.CompactContextToolPlugin>();
        services.AddScoped<ILuBanToolPlugin, Tools.Wiki.WikiToolPlugin>();
        services.AddScoped<ILuBanToolPlugin, Tools.Log.LogToolPlugin>();
        services.AddScoped<ILuBanToolPlugin, Tools.Skill.SkillToolPlugin>();
        services.AddScoped<ILuBanToolPlugin, Tools.SkillManage.SkillManageToolPlugin>();
        services.AddScoped<ILuBanToolPlugin, Tools.McpManage.McpManageToolPlugin>();
        services.AddScoped<ILuBanToolPlugin, Tools.ConnectorManage.ConnectorManageToolPlugin>();
        services.AddScoped<ILuBanToolPlugin, Tools.Interaction.InteractionToolPlugin>();
        services.AddScoped<ILuBanToolPlugin, Tools.SubAgent.TaskToolPlugin>();
        services.AddScoped<ILuBanToolPlugin, Tools.Todo.TodoToolPlugin>();

        // 待办权威状态存储：默认进程内存兜底（宿主应覆盖注册持久化实现，如 DbTodoStateStore）；
        // 变更通知队列为会话级 scoped，与 TodoToolPlugin 和 AgentHost 共用同一会话容器实例
        services.TryAddSingleton<Tools.Todo.ITodoStateStore, Tools.Todo.InMemoryTodoStateStore>();
        services.AddScoped<Tools.Todo.TodoChangeNotifier>();

        LoadExternalPlugins(services, configuration);

        services.AddScoped<ToolPluginRegistry>();

        // 内置 Rules 为不可变定义（构造后只读，IsEnabled 无写入路径）：单例共享；
        // 可变注册表 RuleEngine 仍 scoped，每会话一份，避免跨会话/跨工作区串扰
        services.AddSingleton<IRule, PathAccessRule>();
        services.AddSingleton<IRule, Rules.BuiltIn.BaseBehaviorRule>();
        services.AddSingleton<IRule, Rules.BuiltIn.MemoryRecallRule>();
        services.AddSingleton<BuiltinRuleCatalog>();
        // 内置规则带判定逻辑，无法用数据行等价表达：始终由代码内置提供（可通过 DB 行停用），
        // CapabilitySource=Config 只作用于技能（技能正文可完整落表）。
        services.AddScoped<RuleEngine>();

        // 注册 MCP（scoped：每会话一份，避免跨会话/跨工作区共享可变注册表）
        services.AddScoped<IMCPClient, FileSystemMCPClient>();
        services.AddScoped<MCPRegistry>();

        // 内置 Skills 为纯提示词模板（无状态）：单例共享；
        // 可变注册表 SkillRegistry 仍 scoped，每会话一份，避免跨会话/跨工作区串扰
        services.AddSingleton<ISkill, BrainstormingSkill>();
        services.AddSingleton<ISkill, CodeReviewSkill>();
        services.AddSingleton<ISkill, DocumentationSkill>();
        services.AddSingleton<ISkill, CodeRefactorSkill>();
        services.AddSingleton<ISkill, TestGenerationSkill>();
        services.AddSingleton<ISkill, CodeExplainSkill>();
        services.AddSingleton<ISkill, DebugAssistantSkill>();
        services.AddSingleton<ISkill, GitCommitSkill>();
        services.AddSingleton<ISkill, FindSkillsSkill>();
        services.AddSingleton<ISkill, AgentsMdGeneratorSkill>();
        services.AddSingleton<BuiltinSkillCatalog>();
        // Config 模式（数据库宿主）：代码内置技能不进入运行期注册表，只保留定义条目录供宿主 seed；
        // 判定延后到解析时读 IOptions，宿主用 services.Configure<LuBanAgentOptions> 即可切换，无需改配置节。
        services.AddScoped<SkillRegistry>(sp => new SkillRegistry(
            UseCodeBuiltinCapabilities(sp) ? sp.GetServices<ISkill>() : Array.Empty<ISkill>(),
            sp.GetService<IAppConfigReader>()));

        services.AddScoped<ILuBanAgentFactory, LuBanAgentFactory>();
        // 固定上下文开销（系统提示 + 工具定义）：Agent 构建时写入，宿主压缩器读取
        services.AddScoped<Hosting.AgentContextFootprint>();

        services.AddScoped<PlaywrightSession>();
        services.AddSingleton<ProcessRunner>();
        services.AddSingleton<LuaScriptRunner>();
        services.AddSingleton<ShellEnvironmentDetector>();
        // 后台 Shell（Bash runInBackground）：进程级单例，跨回合存活，宿主退出时统一清理
        services.TryAddSingleton<BackgroundShellRegistry>();
        services.AddScoped<PathGuard>();

        // 工具级取消：单例（跨会话作用域共享）。宿主在请求作用域里按 callId 停止工具，
        // 必须与工具执行所在会话作用域命中同一份登记表，故不能用 Scoped。
        services.TryAddSingleton<ToolInvocationRegistry>();

        // 大日志分析：绑定配置 + 注册流式聚合器（工具组插件在 Task 10 追加注册）
        services.Configure<LogToolOptions>(configuration.GetSection("LuBanAgent:Tools:Log"));
        services.AddSingleton<ILogAggregator, LogAggregator>();

        services.AddSingleton<LuBan.AIAgent.Attachments.IAttachmentProcessor, LuBan.AIAgent.Attachments.DefaultAttachmentProcessor>();

        // 能力资产写入接缝：默认写工作区文件；宿主可 Replace 为数据库实现（工具与确认流程不变）
        services.TryAddScoped<Capabilities.ICapabilityWriter, Capabilities.FileCapabilityWriter>();

        // 注册工具确认服务（scoped：每会话一份，宿主层每轮对话在会话作用域内设置/重置）
        services.AddScoped<ToolConfirmationContext>();
        services.AddScoped<IToolConfirmationService, ToolConfirmationService>();
        // 用户交互提问（scoped：读同一个确认上下文的提问回调与串行门）
        services.AddScoped<IUserInteractionService, UserInteractionService>();

        // 注册本地长期记忆（可选依赖 IEmbeddingGenerator / IUserContext）
        // 注意：ILocalMemoryStore 由宿主注册，框架不再默认注册 SqliteLocalMemoryStore
        services.Configure<LocalMemoryOptions>(configuration.GetSection("LuBanAgent:Tools:LocalMemory"));
        services.AddScoped<ILocalMemoryService, LocalMemoryService>();

        // ===== Orchestration 子系统注册 =====
        // ContextStore 纯内存线程安全字典，可 Singleton
        services.AddSingleton<Orchestration.ContextStore>();

        // 已规划图谱暂存（plan_task 登记 → run_orchestration 取用）
        services.AddSingleton<Orchestration.GraphPlanStore>();

        // 编排进度出口：宿主可在调用 AddLuBanAgent 前覆盖注册 UI 实现，否则保持 no-op
        services.TryAddSingleton<Orchestration.IOrchestrationProgressSink, Orchestration.NullOrchestrationProgressSink>();

        // 任务子智能体（TaskSubAgent）活动出口：同上，宿主替换后界面才能看到子智能体的思考/正文/工具调用
        services.TryAddSingleton<Tools.SubAgent.ISubAgentActivitySink, Tools.SubAgent.NullSubAgentActivitySink>();

        // SubAgent 角色注册表
        services.AddSingleton<Orchestration.SubAgentRoleRegistry>();

        // context-build 注入构造器：常规对话（SessionChatHistoryProvider）与编排分支（Orchestrator）共用
        // scoped：依赖 RuleEngine（scoped），与消费者同为会话作用域，避免 captive dependency
        services.AddScoped<Rules.ContextInjectBuilder>();

        // SubAgentFactory / DagScheduler / Orchestrator 依赖 Scoped 的 LuBanAgentFactory，必须 Scoped
        services.AddScoped<Orchestration.SubAgentFactory>();
        // 子智能体执行器接缝：默认实现为 SubAgentFactory（直接创建子智能体）；启用 A2A 后由入口替换
        services.AddScoped<Orchestration.ISubAgentExecutor>(sp => sp.GetRequiredService<Orchestration.SubAgentFactory>());
        services.AddScoped<Orchestration.DagScheduler>();

        // 规划器：LlmTaskPlanner 依赖 IChatClient（通常 Scoped）+ 可选 IProviderRouter（PlannerModel 路由），必须 Scoped
        services.AddScoped<Orchestration.Planner.LlmTaskPlanner>();
        services.AddScoped<Orchestration.Planner.ITaskPlanner>(sp => sp.GetRequiredService<Orchestration.Planner.LlmTaskPlanner>());

        services.AddScoped<Orchestration.IOrchestrator, Orchestration.Orchestrator>();

        // 编排工具暴露（按配置 Enabled 开关；由 LLM 经 plan_task/run_orchestration 自行判定）
        var orchestrationEnabled = configuration
            .GetSection("LuBanAgent:Orchestration:Enabled").Get<bool>();
        if (orchestrationEnabled)
        {
            services.AddScoped<ILuBanToolPlugin, Tools.Orchestration.OrchestrationToolPlugin>();
        }

        // ===== 插件体系（PRD §3.4 / §3.5）=====
        // 重要：PluginManager 注册为单例，其构造链只含单例（Loader / 依赖解析器 / 内置目录 /
        // 状态仓储 / 根 DiContainer），不得注入任何 Scoped 服务（SkillRegistry / MCPRegistry /
        // IAgentReloadTrigger / ISessionContext / IWorkspaceContext / IUserContext），否则
        // ValidateScopes=true 下构建即失败（PRD §3.9）。
        services.AddSingleton(new ManifestValidationOptions
        {
            TargetApp = configuration["LuBanAgent:Plugins:TargetApp"],
            HostVersion = configuration["LuBanAgent:Plugins:HostVersion"]
        });
        services.AddSingleton<ManifestValidator>();
        services.AddSingleton<PluginFactory>();

        // 插件 ALC 共享程序集策略：默认与历史硬编码集合一致；宿主可用
        // LuBanAgent:Plugins:AssemblySharing 追加产品 / 厂商程序集前缀或精确名。
        var assemblySharing = new PluginAssemblySharing();
        configuration.GetSection("LuBanAgent:Plugins:AssemblySharing").Bind(assemblySharing);
        assemblySharing.Normalize();
        services.AddSingleton(assemblySharing);

        services.AddSingleton<PluginLoader>();
        services.AddSingleton<PluginDependencyResolver>();
        services.AddSingleton(new PluginManagerOptions
        {
            ShutdownTimeoutSeconds = configuration.GetSection("LuBanAgent:Plugins:ShutdownTimeoutSeconds").Get<int?>() ?? 5,
            UnloadVerificationRounds = configuration.GetSection("LuBanAgent:Plugins:UnloadVerificationRounds").Get<int?>() ?? 8
        });
        // 内置插件（宿主自带的进程内 IPlugin）必须注册为 Singleton：BuiltinPluginCatalog 在单例工厂内
        // 从根容器解析 IEnumerable<IPlugin>，若注册为 Scoped 会触发 ValidateScopes 异常。
        services.AddSingleton(sp => new BuiltinPluginCatalog(sp.GetServices<IPlugin>()));
        services.AddSingleton<IPluginStateRepository>(_ =>
            new PluginStateRepository(configuration["LuBanAgent:Plugins:StateFile"]));
        services.AddSingleton<PluginManager>();

        // ===== 插件权限与凭据安全（PRD §3.7，M3）=====
        // 白名单策略 → 判定器 → 运行期出口门禁，三者均为单例且构造链无 Scoped 依赖。
        // 默认凭据存储为只读实现（配置节点 + 环境变量兜底），宿主可用可写实现覆盖：
        // 用 TryAdd 保证「宿主已注册」时不被本默认实现抢占。
        services.TryAddSingleton<ICredentialKeyAliases>(_ => NullCredentialKeyAliases.Instance);

        // 策略用工厂延迟构造：绑定时经 ICredentialKeyAliases 归一化目录内的历史拼写键，
        // 故别名必须在归一化之前可解析（宿主可用产品别名实现 Replace 覆盖）。
        services.AddSingleton(sp =>
        {
            var options = new PluginSecurityOptions();
            configuration.GetSection("LuBanAgent:Plugins:Security").Bind(options);
            options.Normalize(sp.GetService<ICredentialKeyAliases>());
            return options;
        });

        services.AddSingleton<PluginPermissionEvaluator>();
        services.AddSingleton<PluginPermissionGuard>();
        services.TryAddSingleton<ICredentialStore>(sp =>
            new ConfigurationCredentialStore(configuration, sp.GetService<ICredentialKeyAliases>()));

        // MCP 配置值解析（$credential:<键> → ICredentialStore）：厂商无关，供外部 MCP 带凭据连接
        services.TryAddSingleton<MCP.IMcpConfigValueResolver>(sp =>
            new MCP.CredentialValueResolver(sp.GetRequiredService<ICredentialStore>()));

        // ===== 连接器基础设施（连接器由宿主 / 产品 / 插件显式注册）=====
        services.AddBuiltinConnectors(configuration);

        return services;
    }

    /// <summary>
    /// 添加 LuBan Agent 服务（带自定义 ChatClient）
    /// </summary>
    /// <param name="services">服务集合</param>
    /// <param name="configuration">配置</param>
    /// <param name="chatClientFactory">ChatClient 工厂方法</param>
    /// <returns>服务集合</returns>
    [RequiresUnreferencedCode("AddLuBanAgent loads external plugins via Assembly.Load and GetTypes, which is incompatible with Native AOT trimming.")]
    public static DiContainer AddLuBanAgent(
        this DiContainer services,
        IConfiguration configuration,
        Func<DiContainer, IChatClient> chatClientFactory)
    {
        services.AddSingleton<IChatClient>(chatClientFactory);
        return services.AddLuBanAgent(configuration);
    }

    private static bool UseCodeBuiltinCapabilities(DiContainer sp)
        => (sp.GetService<Microsoft.Extensions.Options.IOptions<LuBanAgentOptions>>()?.Value.CapabilitySource
            ?? CapabilitySource.Code) != CapabilitySource.Config;

    [RequiresUnreferencedCode("Calls Microsoft.Extensions.Configuration.ConfigurationBinder.Get<T>()")]
    private static void LoadExternalPlugins(DiContainer services, IConfiguration configuration)
    {
        var options = configuration.GetSection("LuBanAgent").Get<LuBanAgentOptions>();
        if (options?.ExternalPlugins == null) return;

        foreach (var assemblyName in options.ExternalPlugins)
        {
            try
            {
                var assembly = Assembly.Load(assemblyName);
                var pluginTypes = assembly.GetTypes()
                    .Where(t => typeof(ILuBanToolPlugin).IsAssignableFrom(t) && !t.IsAbstract)
                    .ToList();

                // 诊断：当外部插件程序集中未找到任何 ILuBanToolPlugin 实现时，
                // 提示消费方可能需要在 PublishTrimmed=true 场景下配置 TrimmerRootAssembly
                if (pluginTypes.Count == 0)
                {
                    Logger.Warn($"外部插件程序集 '{assemblyName}' 中未找到任何 ILuBanToolPlugin 实现。"
                        + "若已启用 PublishTrimmed，请确保为该程序集配置 TrimmerRootAssembly 或 "
                        + "使用 [DynamicDependency] 注解以防止类型被裁剪。");
                }

                foreach (var type in pluginTypes)
                {
                    services.AddScoped(typeof(ILuBanToolPlugin), type);
                }
            }
            catch (Exception ex)
            {
                Logger.Error("加载外部插件程序集失败", ex, assemblyName);
                ConsoleUtil.WriteLine($"加载外部插件程序集 '{assemblyName}' 失败: {ex.Message}", color: ConsoleColor.Red);
            }
        }
    }
}