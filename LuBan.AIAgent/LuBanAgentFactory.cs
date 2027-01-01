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
using LuBan.AIAgent.Tools.SubAgent;
using LuBan.AIAgent.Tools.Todo;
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

        var toolGroupInfos = BuildToolGroups(toolGroups, toolsOptions);

        // 工具延迟加载：只常驻核心工具 + search_tools/load_tools，其余按需加载。
        // 关闭或没有可延迟工具时退化为全量，行为与旧版一致。
        DeferredToolPlanner? deferredPlanner = null;
        List<AITool> tools;
        if (opts.DeferredTools.Enabled)
        {
            deferredPlanner = new DeferredToolPlanner(toolGroupInfos, opts.DeferredTools)
            {
                IncludeDescriptions = !IsUnfilteredToolGroups(toolGroups, toolGroupInfos, toolsOptions)
            };
            if (deferredPlanner.IsActive)
            {
                instructions = deferredPlanner.AppendCatalog(instructions);
                tools = deferredPlanner.InitialTools.ToList();
                Logger.Info($"工具延迟加载已启用：常驻 {tools.Count} 个，按需 {toolGroupInfos.Sum(g => g.Tools.Count) - tools.Count} 个");
            }
            else
            {
                deferredPlanner = null;
                tools = FlattenTools(toolGroupInfos);
            }
        }
        else
        {
            tools = FlattenTools(toolGroupInfos);
        }

        // 记录本次构建的固定上下文开销，供宿主压缩器把系统提示与工具定义计入预算
        SetContextFootprint(instructions, tools);

        var functionClient = BuildFunctionClient(tools, opts, modelName, deferred: deferredPlanner);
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
    /// <param name="usageCallId">子智能体归属的 TaskSubAgent 调用标识（编排子智能体为节点标识）；用于用量明细。</param>
    /// <param name="usageName">子智能体任务名称（TaskSubAgent 的 description）；用于用量明细展示。</param>
    /// <returns>LuBanAgent 实例。</returns>
    public Task<LuBanAgent> CreateSubAgentAsync(
        string? modelName,
        IEnumerable<string>? toolGroups,
        string systemPrompt,
        ToolGroupOptions? toolsOptions = null,
        CancellationToken cancellationToken = default,
        string? timingTag = null,
        int? maxIterations = null,
        string? usageCallId = null,
        string? usageName = null)
    {
        var opts = _options.Value;
        var toolGroupInfos = BuildToolGroups(toolGroups, toolsOptions);

        // 子智能体与主智能体一致启用工具延迟加载：先给核心工具 + search_tools/load_tools，
        // 其余按需加载，避免把全部 80+ 工具 schema 常驻每轮请求并诱发无关探索。
        DeferredToolPlanner? deferredPlanner = null;
        List<AITool> tools;
        if (opts.DeferredTools.Enabled)
        {
            deferredPlanner = new DeferredToolPlanner(toolGroupInfos, opts.DeferredTools)
            {
                IncludeDescriptions = !IsUnfilteredToolGroups(toolGroups, toolGroupInfos, toolsOptions)
            };
            if (deferredPlanner.IsActive)
            {
                systemPrompt = deferredPlanner.AppendCatalog(systemPrompt);
                tools = deferredPlanner.InitialTools.ToList();
            }
            else
            {
                deferredPlanner = null;
                tools = FlattenTools(toolGroupInfos);
            }
        }
        else
        {
            tools = FlattenTools(toolGroupInfos);
        }

        // 子智能体用量回传：解析当前回合的 TurnMetrics（Scoped），由装饰器在每次模型调用后上报
        var turnMetrics = _serviceProvider.GetService<Hosting.TurnMetrics>();
        var functionClient = BuildFunctionClient(
            tools, opts, modelName, timingTag, deferred: deferredPlanner, maxIterations: maxIterations,
            usageMetrics: turnMetrics, usageCallId: usageCallId, usageName: usageName);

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
    /// 把系统提示词与工具定义的 token 估算写入会话级上下文足迹。
    /// </summary>
    /// <param name="instructions">最终系统提示词（含 Skill 目录）。</param>
    /// <param name="tools">装饰、排序后的工具列表。</param>
    /// <remarks>
    /// 只做预算口径修正，不改变请求内容。写入失败（如孤立容器未注册）时静默跳过：
    /// 压缩器退化为只估历史正文，与改动前一致。
    /// </remarks>
    private void SetContextFootprint(string instructions, List<AITool> tools)
    {
        var footprint = _serviceProvider.GetService<Hosting.AgentContextFootprint>();
        if (footprint is null)
        {
            return;
        }

        var toolsTokens = 0;
        foreach (var tool in tools)
        {
            toolsTokens += Hosting.TokenEstimation.EstimateTokens(tool.Name);
            toolsTokens += Hosting.TokenEstimation.EstimateTokens(tool.Description);
            if (tool is AIFunction function)
            {
                try
                {
                    toolsTokens += Hosting.TokenEstimation.EstimateTokens(function.JsonSchema.GetRawText());
                }
                catch
                {
                    // schema 读取失败不影响 Agent 构建；少算的部分由压缩留白兜住
                }
            }
        }

        footprint.Set(Hosting.TokenEstimation.EstimateTokens(instructions), toolsTokens);
    }

    /// <summary>
    /// 构建工具列表，应用规则装饰。
    /// </summary>
    /// <param name="toolGroups">工具组筛选，null 表示全部已启用组（不含 opt-in 组）。</param>
    /// <returns>装饰后的工具列表。</returns>
    private List<AITool> BuildTools(IEnumerable<string>? toolGroups, ToolGroupOptions? toolsOptions = null)
        => FlattenTools(BuildToolGroups(toolGroups, toolsOptions));

    /// <summary>
    /// 是否启用了全部实际产出工具的工具组（null 或显式列出所有非空组）。
    /// 未裁剪时目录只列工具名，避免简述常驻 token；空组（如未配置检索源时的 retrieval）不影响判定。
    /// </summary>
    private bool IsUnfilteredToolGroups(
        IEnumerable<string>? toolGroups,
        IReadOnlyList<DeferredToolGroupInfo> builtGroups,
        ToolGroupOptions? toolsOptions)
    {
        if (toolGroups is null)
        {
            return true;
        }

        var requested = new HashSet<string>(
            toolGroups.Where(name => !string.IsNullOrWhiteSpace(name)).Select(name => name.Trim()),
            StringComparer.OrdinalIgnoreCase);
        if (!builtGroups.All(group => requested.Contains(group.Group)))
        {
            return false;
        }

        foreach (var plugin in _pluginRegistry.GetPlugins(null))
        {
            if (!requested.Contains(plugin.GroupName) && plugin.GetTools(_serviceProvider, toolsOptions).Any())
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// 按插件分组构建工具，并逐个应用必填参数守卫与规则装饰。
    /// </summary>
    /// <param name="toolGroups">工具组筛选，null 表示全部已启用组（不含 opt-in 组）。</param>
    /// <param name="toolsOptions">本轮工具参数覆盖。</param>
    /// <returns>分组后的装饰工具；空组不返回。</returns>
    private List<DeferredToolGroupInfo> BuildToolGroups(
        IEnumerable<string>? toolGroups,
        ToolGroupOptions? toolsOptions = null)
    {
        var plugins = _pluginRegistry.GetPlugins(toolGroups);
        var ruleEngine = _serviceProvider.GetService<RuleEngine>();
        var groups = new List<DeferredToolGroupInfo>();

        foreach (var plugin in plugins)
        {
            var tools = plugin.GetTools(_serviceProvider, toolsOptions).Cast<AITool>().ToList();
            if (tools.Count == 0)
            {
                continue;
            }

            var decorated = tools.Select(tool => DecorateTool(tool, ruleEngine)).ToList();
            // 组内按名排序：同一组工具每轮顺序一致，保证系统提示 + 工具定义构成稳定前缀，
            // 供应商的前缀缓存才能命中（顺序随注册表变化会让缓存整体失效）。
            decorated.Sort((left, right) => string.CompareOrdinal(left.Name, right.Name));
            groups.Add(new DeferredToolGroupInfo(
                plugin.GroupName,
                plugin.Description,
                decorated,
                plugin.IsAlwaysInjected));
        }

        return groups;
    }

    /// <summary>把分组工具拍平并按名称排序（不使用延迟加载时的顺序）。</summary>
    private static List<AITool> FlattenTools(IReadOnlyList<DeferredToolGroupInfo> groups)
        => groups
            .SelectMany(group => group.Tools)
            .OrderBy(tool => tool.Name, StringComparer.Ordinal)
            .ToList();

    /// <summary>
    /// 应用必填参数守卫与规则装饰。
    /// </summary>
    /// <param name="tool">原始工具。</param>
    /// <param name="ruleEngine">规则引擎；null 时只加参数守卫。</param>
    /// <returns>装饰后的工具。</returns>
    private static AITool DecorateTool(AITool tool, RuleEngine? ruleEngine)
    {
        // 必填参数守卫在内层：先经规则评估（deny/modify）后，再校验最终参数是否齐全。
        // 已具备工作区根兜底的只读发现类工具（WorkspaceRootFallbackAIFunction）跳过守卫，保留原兜底语义。
        if (tool is AIFunction function && function is not WorkspaceRootFallbackAIFunction)
        {
            tool = new RequiredArgumentGuardAIFunction(function);
        }

        if (ruleEngine != null && tool is AIFunction inner)
        {
            tool = new RuleCheckedAIFunction(inner, ruleEngine);
        }

        return tool;
    }

    /// <summary>
    /// 构建 FunctionInvokingChatClient。
    /// </summary>
    /// <param name="tools">工具列表。</param>
    /// <param name="opts">配置选项。</param>
    /// <param name="modelName">模型名称（格式 "provider:model"），null 表示默认模型。</param>
    /// <param name="timingTag">计时标签（子智能体用）。</param>
    /// <param name="deferred">延迟加载规划器；null 表示不启用。</param>
    /// <param name="usageMetrics">回合级用量采集器；仅子智能体传入，用于回传子智能体用量。</param>
    /// <param name="usageCallId">子智能体归属的 TaskSubAgent 调用标识；用于用量明细。</param>
    /// <param name="usageName">子智能体任务名称；用于用量明细展示。</param>
    /// <returns>FunctionInvokingChatClient（启用延迟加载时外层再包一层工具注入器）。</returns>
    private IChatClient BuildFunctionClient(
        List<AITool> tools,
        LuBanAgentOptions opts,
        string? modelName = null,
        string? timingTag = null,
        DeferredToolPlanner? deferred = null,
        int? maxIterations = null,
        Hosting.TurnMetrics? usageMetrics = null,
        string? usageCallId = null,
        string? usageName = null)
    {
        // 同轮附件降级：首轮全量，首轮响应完成后剥离当前回合 user 消息的附件内容为引用占位。
        var replayMetrics = _serviceProvider.GetService<Hosting.TurnMetrics>();
        IChatClient sanitizedClient = new SanitizingChatClient(
            new AttachmentReplayChatClient(
                ChatClientResilience.Wrap(ResolveChatClient(modelName), opts), replayMetrics),
            opts.LoopGuard);
        if (!string.IsNullOrEmpty(timingTag))
        {
            sanitizedClient = new TimingChatClient(sanitizedClient, timingTag);
        }

        var effectiveMaxIterations = Math.Max(1, opts.MaxToolLoopIterations);
        if (maxIterations is > 0)
        {
            // 预算守卫先于 FunctionInvokingChatClient 的静默停止触发，超限时明确抛出异常，
            // 避免达到上限后把空结果当成正常完成返回给主智能体。
            sanitizedClient = new SubAgentIterationLimitChatClient(sanitizedClient, maxIterations.Value);
            effectiveMaxIterations = Math.Max(1, maxIterations.Value) + 1;
        }

        if (usageMetrics is not null)
        {
            // 包在 FICC 之内，逐次模型调用捕获用量并上报回合采集器；子智能体不经 AgentHost，不会重复计数。
            // 台账并行记账（可选）：逐次上报独立落库，收口强杀/崩溃后已完成轮次的消耗仍可查
            var usageLedger = _serviceProvider.GetService<Sessions.ISubAgentUsageRecorder>();
            sanitizedClient = new SubAgentUsageChatClient(sanitizedClient, usageMetrics, usageCallId, usageName, usageLedger);
        }

        var loggerFactory = _serviceProvider.GetService<ILoggerFactory>();
        var client = new FunctionInvokingChatClient(sanitizedClient, loggerFactory, _serviceProvider)
        {
            MaximumIterationsPerRequest = effectiveMaxIterations,
            // 同轮多工具并发：默认关闭保持串行；Web 宿主开启后并行的多个 TaskSubAgent 子智能体才会真正同时推进。
            // 文件系统/脚本/Git 由 ToolConcurrencyGate 按工作区额外串行，不受此开关放开。
            AllowConcurrentInvocation = opts.ConcurrentToolInvocation
        };

        // 接管工具调用：按「会话 + callId」建「可与回合分离取消」的令牌，供宿主停止单个工具；
        // 同时把 callId 写进异步上下文，让确认回调能把它带回 tool.confirm 帧。
        // 即使登记表未注册也保留这层包装：文件类工具串行闸门必须对所有宿主生效。
        var invocations = _serviceProvider.GetService<ToolInvocationRegistry>();
        // 会话标识参与登记键：模型给的 callId 有的端点只是请求内序号，单用它会跨会话撞车
        var sessionContext = _serviceProvider.GetService<Abstractions.ISessionContext>();
        var sessionId = sessionContext?.SessionId;
        // 宿主拦截器（如重复读取短路）：在真实工具执行前提供短路机会；未注册时为空列表
        var interceptors = _serviceProvider.GetServices<IToolInvocationInterceptor>()?.ToList();
        client.FunctionInvoker = (context, ct) =>
            InvokeToolAsync(invocations, sessionId, () => sessionContext?.EffectiveRoot, interceptors, context, ct);

        // 装饰器必须在 FunctionInvokingChatClient 外层：它在每次 LLM 请求前把「核心 + 已加载」工具
        // 合并进 ChatOptions，FICC 才能把新加载的 schema 发给模型。
        return deferred is { IsActive: true }
            ? new DeferredToolChatClient(client, deferred)
            : client;
    }

    /// <summary>TodoWrite 按会话排队入口（同回复并发多个 TodoWrite 时保持调用发起顺序）。</summary>
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> TodoWriteGates = new(StringComparer.Ordinal);

    /// <summary>
    /// 工具调用包装：登记可单独取消的令牌后执行工具。
    /// </summary>
    /// <param name="invocations">工具调用登记表；为 null 时只执行串行闸门与工具本身。</param>
    /// <param name="sessionId">会话标识（登记键的一部分，用于隔离不同会话的同名 callId）。</param>
    /// <param name="workspaceRootProvider">工作区根提供者（文件类工具串行的资源键）；可为 null。</param>
    /// <param name="interceptors">宿主注册的工具调用拦截器；为 null 或空时不拦截。</param>
    /// <param name="context">调用上下文（含工具与实参）。</param>
    /// <param name="ct">回合令牌。</param>
    /// <returns>工具返回值。</returns>
    /// <remarks>
    /// 只有「内层令牌被取消、回合令牌未取消」才视为用户停止：返回可读结果让模型继续，
    /// 而不是抛异常中断整轮；回合取消一律原样抛出，保持既有的取消语义。
    /// </remarks>
    private static async ValueTask<object?> InvokeToolAsync(
        ToolInvocationRegistry? invocations,
        string? sessionId,
        Func<string?>? workspaceRootProvider,
        IReadOnlyList<IToolInvocationInterceptor>? interceptors,
        FunctionInvocationContext context,
        CancellationToken ct)
    {
        var callId = context.CallContent.CallId ?? "";
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var registered = invocations?.TryRegister(sessionId, callId, context.Function.Name, linked) == true;
        var previousCallId = ToolInvocationRegistry.CurrentCallId;
        var previousToolName = ToolInvocationRegistry.CurrentToolName;
        ToolInvocationRegistry.CurrentCallId = callId;
        ToolInvocationRegistry.CurrentToolName = context.Function.Name;
        IDisposable? lease = null;
        SemaphoreSlim? todoGate = null;
        try
        {
            // 宿主拦截器先于串行闸门与真实执行：命中即短路返回（如同一文件未变更时的重复 Read），不占磁盘资源。
            // 拦截器异常一律放行给真实工具，保证短路优化绝不破坏正常调用。
            if (interceptors is { Count: > 0 })
            {
                foreach (var interceptor in interceptors)
                {
                    ToolInterceptResult? intercepted;
                    try
                    {
                        intercepted = await interceptor.TryInterceptAsync(context, linked.Token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) when (linked.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch
                    {
                        continue;
                    }

                    if (intercepted is not null)
                    {
                        return intercepted.Result;
                    }
                }
            }

            // 同一回复的多个 TodoWrite 可能并发启动：按会话排队，保证按调用发起的先来先执行
            if (string.Equals(context.Function.Name, TodoToolGroup.ToolName, StringComparison.OrdinalIgnoreCase))
            {
                var key = string.IsNullOrWhiteSpace(sessionId) ? "default" : sessionId!;
                var gate = TodoWriteGates.GetOrAdd(key, static _ => new SemaphoreSlim(1, 1));
                await gate.WaitAsync(linked.Token).ConfigureAwait(false);
                todoGate = gate;
            }

            // 文件系统 / 脚本 / Git 共享同一份磁盘资源：即使允许同轮并发，也必须按工作区排队。
            // 其他工具（尤其 TaskSubAgent）不受影响，仍可同时推进。
            if (ToolConcurrencyPolicy.RequiresSerialization(context.Function.Name))
            {
                var resourceKey = workspaceRootProvider?.Invoke();
                if (string.IsNullOrWhiteSpace(resourceKey)) resourceKey = sessionId;
                lease = await ToolConcurrencyGate.AcquireAsync(resourceKey, linked.Token).ConfigureAwait(false);
            }

            var result = await context.Function.InvokeAsync(context.Arguments, linked.Token).ConfigureAwait(false);
            NotifyInvoked(interceptors, context, result);
            return result;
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
            lease?.Dispose();
            todoGate?.Release();
            ToolInvocationRegistry.CurrentCallId = previousCallId;
            ToolInvocationRegistry.CurrentToolName = previousToolName;
            if (registered)
            {
                invocations!.Release(sessionId, callId);
            }
        }
    }

    /// <summary>
    /// 通知拦截器真实工具已返回结果；回调异常一律忽略，不影响正常返回。
    /// </summary>
    private static void NotifyInvoked(
        IReadOnlyList<IToolInvocationInterceptor>? interceptors,
        FunctionInvocationContext context,
        object? result)
    {
        if (interceptors is not { Count: > 0 }) return;
        foreach (var interceptor in interceptors)
        {
            try
            {
                interceptor.OnInvoked(context, result);
            }
            catch
            {
                // 缓存登记失败只影响短路优化命中率，不影响工具结果本身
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
