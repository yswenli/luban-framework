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
*文件名： LuBanAgentFactory
*版本号： V1.0.0.0
*唯一标识：5ecf6fa5-aa2a-4957-8be1-bddf447ca821
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2023/12/4 14:21:20
*描述：LuBan Agent 工厂实现
*
*=================================================
*修改标记
*修改时间：2026/7/31
*修改人： yswenli
*版本号： V1.0.0.0
*描述：提取共享逻辑，新增 CreateSubAgentAsync
*
*****************************************************************************/
namespace LuBan.AIAgent;

/// <summary>
/// LuBan Agent 工厂实现
/// </summary>
public class LuBanAgentFactory : ILuBanAgentFactory, IScoped
{
    private readonly IChatClient _chatClient;
    private readonly IProviderRouter? _providerRouter;
    private readonly ToolPluginRegistry _pluginRegistry;
    private readonly IOptions<LuBanAgentOptions> _options;
    private readonly DiContainer _serviceProvider;

    /// <summary>
    /// 创建 LuBanAgentFactory 实例
    /// </summary>
    /// <param name="chatClient">聊天客户端（默认模型）</param>
    /// <param name="pluginRegistry">工具插件注册表</param>
    /// <param name="options">配置选项</param>
    /// <param name="serviceProvider">服务提供者</param>
    /// <param name="providerRouter">模型提供者路由（可选，注册后支持按 modelName 路由）</param>
    public LuBanAgentFactory(
        IChatClient chatClient,
        ToolPluginRegistry pluginRegistry,
        IOptions<LuBanAgentOptions> options,
        DiContainer serviceProvider,
        IProviderRouter? providerRouter = null)
    {
        // 默认客户端统一套容错重试：覆盖主对话、摘要压缩（历史压缩也使用该实例）
        _chatClient = ChatClientResilience.Wrap(chatClient, options.Value);
        _pluginRegistry = pluginRegistry;
        _options = options;
        _serviceProvider = serviceProvider;
        _providerRouter = providerRouter;
    }

    /// <summary>
    /// 创建 Agent 实例
    /// </summary>
    public Task<LuBanAgent> CreateAsync(
        string? modelName = null,
        string? systemPrompt = null,
        IEnumerable<string>? toolGroups = null,
        string? retrievalMode = null,
        bool useSessionHistory = false,
        ToolGroupOptions? toolsOptions = null,
        CancellationToken cancellationToken = default)
    {
        var opts = _options.Value;
        var instructions = systemPrompt ?? opts.SystemPrompt ?? "你是一个智能助手。";

        // 注入 Skill 清单：只要 CatalogEnabled 且确有 Skill 就注入，显式 systemPrompt 也不例外。
        // 旧实现仅在 systemPrompt 为空时注入，而产品侧 Profile（NormalAgentProfile/LlmWikiAgentProfile）
        // 始终显式传 prompt，导致系统提示词里从来没有 Skill 目录，模型只能盲猜或额外调 ListSkills。
        var skillToolOptions = toolsOptions?.Skill ?? opts.Tools.Skill;
        if (skillToolOptions.CatalogEnabled)
        {
            var skillRegistry = _serviceProvider.GetService<Skills.SkillRegistry>();
            // 0 个 Skill 时不注入：清单里只有"当前无可用 Skill"，纯属噪声，
            // 还会让模型误以为有清单就必须先用 UseSkill。
            if (skillRegistry != null && skillRegistry.GetAll().Count > 0)
            {
                var catalog = skillRegistry.BuildCatalogPrompt(skillToolOptions.CatalogMaxEntries);
                instructions = $"{instructions}\n\n{catalog}";
            }
        }

        var tools = BuildTools(toolGroups, toolsOptions);

        var functionClient = BuildFunctionClient(tools, opts, modelName);
        var historyProvider = BuildHistoryProvider(useSessionHistory, opts);

        var agent = new ChatClientAgent(
            functionClient,
            new ChatClientAgentOptions
            {
                Name = "LuBanAgent",
                Description = opts.Description ?? "LuBan AI Agent",
                ChatOptions = new ChatOptions
                {
                    Instructions = instructions,
                    Tools = tools
                },
                ChatHistoryProvider = historyProvider,
                ThrowOnChatHistoryProviderConflict = false,
                WarnOnChatHistoryProviderConflict = false
            },
            null,
            _serviceProvider);

        var retrievalService = _serviceProvider.GetService<Retrieval.IRetrievalService>();
        var sessionManager = _serviceProvider.GetService<Sessions.ISessionManager>();
        var sessionContext = _serviceProvider.GetService<Abstractions.ISessionContext>();
        return Task.FromResult(new LuBanAgent(
            agent,
            retrievalService,
            retrievalMode,
            sessionManager,
            historyProvider,
            sessionContext));
    }

    /// <summary>
    /// 创建 SubAgent 实例。静默创建，不打印工具列表，不启用 SessionHistory。
    /// </summary>
    /// <param name="modelName">模型名称（格式 "provider:model"，经 IProviderRouter 路由；null 表示默认模型）。</param>
    /// <param name="toolGroups">工具组列表，null 表示全部已启用组（不含 opt-in 组）。</param>
    /// <param name="systemPrompt">系统提示词。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>LuBanAgent 实例。</returns>
    public Task<LuBanAgent> CreateSubAgentAsync(
        string? modelName,
        IEnumerable<string>? toolGroups,
        string systemPrompt,
        ToolGroupOptions? toolsOptions = null,
        CancellationToken cancellationToken = default,
        string? timingTag = null)
    {
        var opts = _options.Value;
        var tools = BuildTools(toolGroups, toolsOptions);

        var functionClient = BuildFunctionClient(tools, opts, modelName, timingTag);

        var agent = new ChatClientAgent(
            functionClient,
            new ChatClientAgentOptions
            {
                Name = "SubAgent",
                Description = "LuBan SubAgent for Orchestration",
                ChatOptions = new ChatOptions
                {
                    Instructions = systemPrompt,
                    Tools = tools
                }
            },
            null,
            _serviceProvider);

        return Task.FromResult(new LuBanAgent(agent));
    }

    /// <summary>
    /// 构建工具列表，应用规则装饰。
    /// </summary>
    /// <param name="toolGroups">工具组筛选，null 表示全部已启用组（不含 opt-in 组）。</param>
    /// <returns>装饰后的工具列表。</returns>
    private List<AITool> BuildTools(IEnumerable<string>? toolGroups, ToolGroupOptions? toolsOptions = null)
    {
        var plugins = _pluginRegistry.GetPlugins(toolGroups);

        var tools = plugins
            .SelectMany(p => p.GetTools(_serviceProvider, toolsOptions))
            .Cast<AITool>()
            .ToList();

        var ruleEngine = _serviceProvider.GetService<RuleEngine>();
        // 必填参数守卫在内层：先经规则评估（deny/modify）后，再校验最终参数是否齐全。
        // 已具备工作区根兜底的只读发现类工具（WorkspaceRootFallbackAIFunction）跳过守卫，保留原兜底语义。
        tools = tools
            .Select(t => t is AIFunction f && f is not WorkspaceRootFallbackAIFunction
                ? (AITool)new RequiredArgumentGuardAIFunction(f)
                : t)
            .ToList();
        if (ruleEngine != null)
        {
            tools = tools
                .Select(t => t is AIFunction f ? new RuleCheckedAIFunction(f, ruleEngine) : t)
                .ToList();
        }
        // 按工具名排序：同一组工具每轮顺序一致，保证系统提示 + 工具定义构成稳定前缀，
        // 供应商的前缀缓存才能命中（顺序随注册表变化会让缓存整体失效）。
        tools = tools.OrderBy(t => t.Name, StringComparer.Ordinal).ToList();

        return tools;
    }

    /// <summary>
    /// 构建 FunctionInvokingChatClient。
    /// </summary>
    /// <param name="tools">工具列表。</param>
    /// <param name="opts">配置选项。</param>
    /// <param name="modelName">模型名称（格式 "provider:model"），null 表示默认模型。</param>
    /// <returns>FunctionInvokingChatClient 实例。</returns>
    private FunctionInvokingChatClient BuildFunctionClient(List<AITool> tools, LuBanAgentOptions opts, string? modelName = null, string? timingTag = null)
    {
        IChatClient sanitizedClient = new SanitizingChatClient(
            ChatClientResilience.Wrap(ResolveChatClient(modelName), opts));
        if (!string.IsNullOrEmpty(timingTag))
        {
            sanitizedClient = new TimingChatClient(sanitizedClient, timingTag);
        }
        var loggerFactory = _serviceProvider.GetService<ILoggerFactory>();
        var client = new FunctionInvokingChatClient(sanitizedClient, loggerFactory, _serviceProvider)
        {
            MaximumIterationsPerRequest = Math.Max(1, opts.MaxToolLoopIterations),
            // 同轮多工具并发：默认关闭保持串行；Web 宿主开启后并行的多个 Task 子代理才会真正同时推进。
            AllowConcurrentInvocation = opts.ConcurrentToolInvocation
        };

        // 接管工具调用：按「会话 + callId」建「可与回合分离取消」的令牌，供宿主停止单个工具；
        // 同时把 callId 写进异步上下文，让确认回调能把它带回 tool.confirm 帧。
        var invocations = _serviceProvider.GetService<ToolInvocationRegistry>();
        if (invocations is not null)
        {
            // 会话标识参与登记键：模型给的 callId 有的端点只是请求内序号，单用它会跨会话撞车
            var sessionId = _serviceProvider.GetService<Abstractions.ISessionContext>()?.SessionId;
            client.FunctionInvoker = (context, ct) => InvokeToolAsync(invocations, sessionId, context, ct);
        }

        return client;
    }

    /// <summary>
    /// 工具调用包装：登记可单独取消的令牌后执行工具。
    /// </summary>
    /// <param name="invocations">工具调用登记表。</param>
    /// <param name="sessionId">会话标识（登记键的一部分，用于隔离不同会话的同名 callId）。</param>
    /// <param name="context">调用上下文（含工具与实参）。</param>
    /// <param name="ct">回合令牌。</param>
    /// <returns>工具返回值。</returns>
    /// <remarks>
    /// 只有「内层令牌被取消、回合令牌未取消」才视为用户停止：返回可读结果让模型继续，
    /// 而不是抛异常中断整轮；回合取消一律原样抛出，保持既有的取消语义。
    /// </remarks>
    private static async ValueTask<object?> InvokeToolAsync(
        ToolInvocationRegistry invocations,
        string? sessionId,
        FunctionInvocationContext context,
        CancellationToken ct)
    {
        var callId = context.CallContent.CallId ?? "";
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var registered = invocations.TryRegister(sessionId, callId, context.Function.Name, linked);
        var previousCallId = ToolInvocationRegistry.CurrentCallId;
        var previousToolName = ToolInvocationRegistry.CurrentToolName;
        ToolInvocationRegistry.CurrentCallId = callId;
        ToolInvocationRegistry.CurrentToolName = context.Function.Name;
        try
        {
            return await context.Function.InvokeAsync(context.Arguments, linked.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // 整轮取消：原样抛出，由上层按既有口径收尾
            throw;
        }
        catch (OperationCanceledException) when (linked.IsCancellationRequested)
        {
            // 只停止本次调用：回合继续，模型收到「已被用户停止」的结果
            return ToolResult.Stop<object>();
        }
        finally
        {
            ToolInvocationRegistry.CurrentCallId = previousCallId;
            ToolInvocationRegistry.CurrentToolName = previousToolName;
            if (registered)
            {
                invocations.Release(sessionId, callId);
            }
        }
    }

    /// <summary>
    /// 按模型名称解析聊天客户端。未指定模型或未注册路由时使用注入的默认客户端；路由失败回退默认客户端。
    /// </summary>
    /// <param name="modelName">模型名称（格式 "provider:model"）。</param>
    /// <returns>聊天客户端实例。</returns>
    private IChatClient ResolveChatClient(string? modelName)
    {
        if (string.IsNullOrEmpty(modelName) || _providerRouter == null)
            return _chatClient;
        try
        {
            return _providerRouter.CreateChatClient(modelName);
        }
        catch (Exception ex)
        {
            Logger.Warn($"模型 '{modelName}' 路由失败（{ex.Message}），回退默认模型");
            return _chatClient;
        }
    }

    /// <summary>
    /// 构建 SessionChatHistoryProvider（仅当 useSessionHistory 为 true 时）。
    /// </summary>
    /// <param name="useSessionHistory">是否启用会话历史。</param>
    /// <param name="opts">配置选项。</param>
    /// <returns>ChatHistoryProvider 实例或 null。</returns>
    private Sessions.SessionChatHistoryProvider? BuildHistoryProvider(bool useSessionHistory, LuBanAgentOptions opts)
    {
        if (!useSessionHistory
            || _serviceProvider.GetService<ISessionManager>() is not { } sessionManager)
            return null;

        var ruleEngine = _serviceProvider.GetService<RuleEngine>();
        var sessionContext = _serviceProvider.GetRequiredService<ISessionContext>();
        return new SessionChatHistoryProvider(
            sessionContext,
            sessionManager,
            _chatClient,
            opts.Session.CompactTargetMessages,
            opts.Session.CompactThreshold,
            ruleEngine,
            _serviceProvider);
    }

}
