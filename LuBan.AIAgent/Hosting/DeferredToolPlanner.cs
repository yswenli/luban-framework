/****************************************************************************
  _           ____                ______                     __          __        _
 | |         |  _ \              |  ____|                    \ \        / /       | |
 | |     _   | |_) | __ _ _ __   | |__ _ __ __ _ _ __ ___   __\ \  /\  / /__ _ __| | __
 | |    | |  |  _ < / _` | '_ \  |  __| '__/ _` | '_ ` _ \ / _ \\ \/  \/ / _ \| '__|/ /
 | |____| |__| |_) | (_| | | | |_| |  | | | (_| | | | | | |  __/ \  /\  / (_) | |  |   <
 |______\__,_|____/ \__,_|_| |_(_)_|  |_|  \__,_|_| |_| |_|\___| \/  \/ \___/|_|  |_|\_\
 *Copyright @ yswenli All Rights Reserved.
 *CLR版本： .net10.0
 *命名空间：LuBan.AIAgent.Hosting
 *文件名： DeferredToolPlanner
 *描述：核心工具常驻 + 其余工具按需加载的规划器与请求侧注入器
 *
 *****************************************************************************/
namespace LuBan.AIAgent.Hosting;

/// <summary>一个工具分组（用于目录展示与按组加载）。</summary>
/// <param name="Group">分组名（插件 GroupName）。</param>
/// <param name="Description">分组说明（插件 Description）。</param>
/// <param name="Tools">该组已装饰、已排序的工具。</param>
/// <param name="AlwaysInjected">该组是否必须常驻（框架的 AlwaysInjected 语义）。</param>
public sealed record DeferredToolGroupInfo(
    string Group,
    string? Description,
    IReadOnlyList<AITool> Tools,
    bool AlwaysInjected = false);

/// <summary>一个可延迟加载的工具。</summary>
/// <param name="Group">所属分组。</param>
/// <param name="GroupDescription">分组说明。</param>
/// <param name="Tool">工具实例。</param>
public sealed record DeferredToolEntry(
    string Group,
    string? GroupDescription,
    AITool Tool);

/// <summary>
/// 工具延迟加载规划器：决定首轮发哪些工具、如何搜索/加载其余工具。
/// </summary>
/// <remarks>
/// 全量工具 schema 是每轮固定开销（实测 88 个工具约 3.7 万字符），
/// 其中大部分与当前会话主题无关。这里只常驻核心工具与两个元工具（search_tools / load_tools），
/// 其余工具在模型需要时按组或按名加入本会话后续请求。
/// </remarks>
public sealed class DeferredToolPlanner
{
    private readonly DeferredToolOptions _options;
    private readonly List<DeferredToolEntry> _entries = [];
    private readonly List<AITool> _coreTools = [];
    private readonly List<AITool> _metaTools = [];
    private readonly HashSet<string> _loaded = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>创建规划器。</summary>
    /// <param name="groups">按插件分组后的工具。</param>
    /// <param name="options">延迟加载配置。</param>
    public DeferredToolPlanner(IReadOnlyList<DeferredToolGroupInfo> groups, DeferredToolOptions options)
    {
        _options = options;
        var coreNames = new HashSet<string>(
            options.CoreTools.Where(name => !string.IsNullOrWhiteSpace(name)).Select(name => name.Trim()),
            StringComparer.OrdinalIgnoreCase);

        // 核心工具优先按名字命中；同名工具只保留第一个（装饰器已保证名称唯一）
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var group in groups)
        {
            foreach (var tool in group.Tools)
            {
                if ((coreNames.Contains(tool.Name) || group.AlwaysInjected) && seen.Add(tool.Name))
                {
                    _coreTools.Add(tool);
                }
            }
        }

        foreach (var group in groups)
        {
            foreach (var tool in group.Tools)
            {
                if (coreNames.Contains(tool.Name) || group.AlwaysInjected || !seen.Add(tool.Name))
                {
                    continue;
                }

                _entries.Add(new DeferredToolEntry(group.Group, group.Description, tool));
            }
        }

        if (_entries.Count == 0)
        {
            // 没有可延迟的工具：退化为全量，避免出现“提示可加载但一个都加载不到”的空目录
            foreach (var tool in groups.SelectMany(g => g.Tools))
            {
                if (!_coreTools.Any(item => string.Equals(item.Name, tool.Name, StringComparison.OrdinalIgnoreCase)))
                {
                    _coreTools.Add(tool);
                }
            }

            return;
        }

        var groupHost = new DeferredToolGroup(this);
        // 元工具同样走必填参数守卫：模型漏传 query 时返回可读提示，而不是底层参数绑定异常
        _metaTools.Add(new RequiredArgumentGuardAIFunction(
            AIFunctionFactoryHelper.Create(groupHost, nameof(DeferredToolGroup.SearchTools), name: "search_tools")));
        _metaTools.Add(new RequiredArgumentGuardAIFunction(
            AIFunctionFactoryHelper.Create(groupHost, nameof(DeferredToolGroup.LoadTools), name: "load_tools")));
    }

    /// <summary>首轮发送的工具：核心工具 + 元工具；没有可延迟工具时为全量。</summary>
    public IReadOnlyList<AITool> InitialTools => [.. _coreTools, .. _metaTools];

    /// <summary>是否实际发生了延迟（没有可延迟工具时为 false）。</summary>
    public bool IsActive => _entries.Count > 0;

    /// <summary>当前已加载（本会话持续可用）的延迟工具名。</summary>
    public IReadOnlyCollection<string> LoadedToolNames => _loaded;

    /// <summary>
    /// 目录是否输出分组与工具的用途简述。默认 false（启用全部工具组时只列名称，节省常驻 token）；
    /// 工具组经预设裁剪后由工厂显式设为 true，帮助模型判断剩余工具用途。
    /// </summary>
    public bool IncludeDescriptions { get; set; }

    /// <summary>
    /// 把工具目录追加到系统提示词。
    /// </summary>
    /// <param name="instructions">已构建的完整系统提示词。</param>
    /// <returns>追加目录后的提示词；无可延迟工具时原样返回。</returns>
    public string AppendCatalog(string instructions)
    {
        if (!IsActive)
        {
            return instructions;
        }

        var builder = new StringBuilder(instructions);
        builder.AppendLine();
        builder.AppendLine();
        builder.AppendLine("## 延迟加载工具");
        builder.AppendLine("为控制上下文开销，除核心工具外的工具按需加载：");
        builder.AppendLine("- `search_tools(query)`：按关键词或工具组搜索尚未加载的工具；");
        builder.AppendLine("- `load_tools(group)` 或 `load_tools(\"ToolName,ToolName\")`：加载工具组或指定工具；");
        builder.AppendLine("- 加载后本会话后续请求可直接调用，无需重复加载。");
        AppendCatalogBody(builder);
        return builder.ToString();
    }

    /// <summary>
    /// 构造本次请求的工具列表：核心 + 元工具 + 已加载工具 + 调用方额外工具。
    /// </summary>
    /// <param name="existing">调用方现有工具（可能包含已加载工具或运行时追加工具）。</param>
    /// <returns>去重后的工具列表。</returns>
    public List<AITool> BuildRequestTools(IEnumerable<AITool>? existing = null)
    {
        var result = new List<AITool>(_coreTools.Count + _metaTools.Count + _loaded.Count);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void Add(AITool tool)
        {
            if (names.Add(tool.Name))
            {
                result.Add(tool);
            }
        }

        foreach (var tool in _coreTools.Concat(_metaTools))
        {
            Add(tool);
        }

        foreach (var tool in existing ?? [])
        {
            Add(tool);
        }

        foreach (var entry in _entries)
        {
            if (_loaded.Contains(entry.Tool.Name))
            {
                Add(entry.Tool);
            }
        }

        return result;
    }

    /// <summary>搜索尚未加载的工具。</summary>
    /// <param name="query">关键词、工具名或分组名；多个词用空格或标点分隔（词间取「全部命中」）。</param>
    /// <returns>候选列表文本。</returns>
    public string Search(string? query)
    {
        if (!IsActive)
        {
            return "当前没有可延迟加载的工具，核心工具已全部可用。";
        }

        var keyword = (query ?? "").Trim();
        if (keyword.Length == 0)
        {
            return GroupCatalogText();
        }

        var matches = RankCandidates(keyword);

        if (matches.Count == 0)
        {
            return $"未找到与「{keyword}」匹配的工具。\n{GroupCatalogText()}";
        }

        var builder = new StringBuilder();
        builder.AppendLine($"找到 {matches.Count} 个工具（用 load_tools(group) 或 load_tools(\"ToolName\") 加载）：");
        foreach (var entry in matches)
        {
            builder.Append("- [").Append(entry.Group).Append("] ").Append(entry.Tool.Name);
            var description = Trim(entry.Tool.Description, 90);
            if (description.Length > 0)
            {
                builder.Append("：").Append(description);
            }

            builder.AppendLine();
        }

        return builder.ToString().TrimEnd();
    }

    /// <summary>按分组名或工具名加载工具。</summary>
    /// <param name="query">分组名（如 git）或逗号/空格分隔的工具名。</param>
    /// <returns>加载结果文本。</returns>
    public string Load(string? query)
    {
        var keyword = (query ?? "").Trim().Trim('"', '\'', '`');
        if (keyword.Length == 0)
        {
            return "请传入工具组名（如 git）或工具名（如 \"GitCommitAsync,GitPushAsync\"）。";
        }

        var selected = new List<DeferredToolEntry>();

        // 1) 整组加载：分组名大小写不敏感
        var groupMatches = _entries
            .Where(entry => string.Equals(entry.Group, keyword, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (groupMatches.Count > 0)
        {
            selected.AddRange(groupMatches);
        }
        else
        {
            // 2) 按工具名加载：支持逗号、分号、空白分隔
            var tokens = keyword
                .Split([',', ';', '，', '；', ' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            foreach (var token in tokens)
            {
                // 兼容模型按 C# 方法名（带 Async）或模型可见名（M.E.AI 已裁掉 Async）书写
                var normalized = NormalizeToolName(token);
                var exact = _entries.FirstOrDefault(entry =>
                    string.Equals(NormalizeToolName(entry.Tool.Name), normalized, StringComparison.OrdinalIgnoreCase));
                if (exact is not null && !selected.Contains(exact))
                {
                    selected.Add(exact);
                }
            }
        }

        if (selected.Count == 0)
        {
            return $"未找到工具或工具组「{keyword}」。\n{Search(keyword)}";
        }

        var added = new List<string>();
        foreach (var entry in selected)
        {
            if (_loaded.Add(entry.Tool.Name))
            {
                added.Add(entry.Tool.Name);
            }
        }

        AddToCurrentRequest(selected.Select(entry => entry.Tool));

        var builder = new StringBuilder();
        builder.AppendLine(added.Count > 0
            ? $"已加载 {added.Count} 个工具：{string.Join(", ", added)}。"
            : "所选工具已加载，可直接调用。");
        builder.Append("加载后本会话后续请求可直接调用，无需重复加载。");
        return builder.ToString();
    }

    /// <summary>search_tools 空查询或无命中时的目录兜底，与常驻目录保持一致。</summary>
    private string GroupCatalogText()
    {
        var builder = new StringBuilder();
        AppendCatalogBody(builder);
        return builder.ToString().TrimEnd();
    }

    private void AppendCatalogBody(StringBuilder builder)
    {
        var groups = _entries
            .GroupBy(entry => entry.Group, StringComparer.OrdinalIgnoreCase)
            .OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (_options.CatalogListTools)
        {
            builder.AppendLine(IncludeDescriptions
                ? "可按需加载的工具（仅列名称与用途，调用前用 `load_tools(\"ToolName\")` 展开完整参数）："
                : "可按需加载的工具（仅列名称，调用前用 `load_tools(\"ToolName\")` 展开完整参数与用途）：");
            var listed = 0;
            var truncated = false;
            var maxEntries = Math.Max(0, _options.CatalogMaxEntries);
            foreach (var group in groups)
            {
                var entries = group
                    .OrderBy(entry => entry.Tool.Name, StringComparer.OrdinalIgnoreCase)
                    .ToList();
                AppendGroupHeader(builder, group.Key, entries.Count,
                    IncludeDescriptions ? group.First().GroupDescription : null);
                foreach (var entry in entries)
                {
                    if (listed >= maxEntries)
                    {
                        truncated = true;
                        break;
                    }

                    builder.Append("  - ").Append(entry.Tool.Name);
                    if (IncludeDescriptions)
                    {
                        var description = Trim(entry.Tool.Description, _options.CatalogDescriptionMaxChars);
                        if (description.Length > 0)
                        {
                            builder.Append("：").Append(description);
                        }
                    }

                    builder.AppendLine();
                    listed++;
                }
            }

            if (truncated)
            {
                builder.AppendLine("（名单已达条数上限，其余工具请用 `search_tools` 查询）");
            }
        }
        else
        {
            builder.AppendLine("可用工具组：");
            foreach (var group in groups)
            {
                AppendGroupHeader(builder, group.Key, group.Count(),
                    IncludeDescriptions ? group.First().GroupDescription : null);
            }
        }
    }

    /// <summary>
    /// 把刚加载的工具补进当前工具循环的 ChatOptions。
    /// </summary>
    /// <param name="tools">工具集合。</param>
    /// <remarks>
    /// 当前回合由 FunctionInvokingChatClient 持有 options；下一回合由 DeferredToolChatClient 重新合并。
    /// 两边都做，模型加载后能立刻在下一轮工具调用里看到新 schema。
    /// </remarks>
    private static void AddToCurrentRequest(IEnumerable<AITool> tools)
    {
        var options = FunctionInvokingChatClient.CurrentContext?.Options;
        if (options is null)
        {
            return;
        }

        options.Tools ??= new List<AITool>();
        foreach (var tool in tools)
        {
            if (options.Tools.Any(existing => string.Equals(existing.Name, tool.Name, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            try
            {
                options.Tools.Add(tool);
            }
            catch (NotSupportedException)
            {
                // 只读集合：下一回合由 DeferredToolChatClient 负责补上
                return;
            }
        }
    }

    /// <summary>多词查询的分隔符：空白与常见中英文标点。</summary>
    private static readonly char[] QuerySeparators =
    [
        ' ', '\t', '\r', '\n', ',', '，', ';', '；', '、', '。', ':', '：', '/', '|', '\\', '(', ')', '（', '）'
    ];

    /// <summary>
    /// 按关键词筛选并按相关度排序候选工具。
    /// </summary>
    /// <param name="keyword">已 Trim 的查询串。</param>
    /// <returns>按相关度排序的候选（已截断到 MaxSearchResults）。</returns>
    /// <remarks>
    /// 查询先切成词，词间取 AND（全部词都命中工具名、分组名或描述之一才算命中）；
    /// 一个全命中的都没有时退回「至少命中一个词」，保证多词长句仍有候选而不是空结果。
    /// 排序：命中词数降序 → 命中字段权重（工具名 3 / 分组名 2 / 描述 1）降序 → 分组名、工具名兜底，保证结果稳定。
    /// </remarks>
    private List<DeferredToolEntry> RankCandidates(string keyword)
    {
        var tokens = Tokenize(keyword);
        var scored = new List<(DeferredToolEntry Entry, int Matched, int Weight)>();
        foreach (var entry in _entries)
        {
            var matched = 0;
            var weight = 0;
            foreach (var token in tokens)
            {
                if (Contains(entry.Tool.Name, token))
                {
                    matched++;
                    weight += 3;
                }
                else if (Contains(entry.Group, token))
                {
                    matched++;
                    weight += 2;
                }
                else if (Contains(entry.Tool.Description, token))
                {
                    matched++;
                    weight += 1;
                }
            }

            if (matched > 0)
            {
                scored.Add((entry, matched, weight));
            }
        }

        // 词间 AND：优先只保留全部词都命中的；全无收获时退回部分命中
        var allMatched = scored.Where(item => item.Matched == tokens.Count).ToList();
        var candidates = allMatched.Count > 0 ? allMatched : scored;

        return candidates
            .OrderByDescending(item => item.Matched)
            .ThenByDescending(item => item.Weight)
            .ThenBy(item => item.Entry.Group, StringComparer.OrdinalIgnoreCase)
            .ThenBy(item => item.Entry.Tool.Name, StringComparer.OrdinalIgnoreCase)
            .Take(Math.Max(1, _options.MaxSearchResults))
            .Select(item => item.Entry)
            .ToList();
    }

    /// <summary>把查询串切成词：按空白与中英文标点切分、去重（忽略大小写）；切不出词时用整串。</summary>
    private static List<string> Tokenize(string keyword)
    {
        var tokens = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var token in keyword.Split(QuerySeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (seen.Add(token))
            {
                tokens.Add(token);
            }
        }

        if (tokens.Count == 0)
        {
            tokens.Add(keyword);
        }

        return tokens;
    }

    private static bool Contains(string? text, string keyword)
        => !string.IsNullOrEmpty(text) && text.Contains(keyword, StringComparison.OrdinalIgnoreCase);

    private static string NormalizeToolName(string name)
        => name.EndsWith("Async", StringComparison.OrdinalIgnoreCase) ? name[..^5] : name;

    private void AppendGroupHeader(StringBuilder builder, string name, int count, string? description)
    {
        builder.Append("- ").Append(name).Append("（").Append(count).Append(" 个）");
        var compact = Trim(description, _options.GroupDescriptionMaxChars);
        if (compact.Length > 0)
        {
            builder.Append("：").Append(compact);
        }

        builder.AppendLine();
    }

    private static string Trim(string? text, int maxChars)
    {
        if (string.IsNullOrWhiteSpace(text) || maxChars <= 0)
        {
            return string.Empty;
        }

        var compact = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (compact.Length <= maxChars)
        {
            return compact;
        }

        // 截断位置不能落在 UTF-16 代理对中间，否则会出现孤立的高/低代理字符
        var cut = maxChars;
        if (char.IsHighSurrogate(compact[cut - 1]) && char.IsLowSurrogate(compact[cut]))
        {
            cut--;
        }

        return compact[..cut] + "…";
    }
}

/// <summary>
/// 延迟加载的元工具组：search_tools / load_tools。
/// </summary>
/// <param name="planner">规划器。</param>
public sealed class DeferredToolGroup(DeferredToolPlanner planner)
{
    /// <summary>按关键词或分组搜索尚未加载的工具。</summary>
    /// <param name="query">关键词、工具名或分组名。</param>
    /// <returns>候选工具列表与加载提示。</returns>
    [Description("搜索尚未加载的工具（按关键词、工具名或分组名，可传多个词，词间取全部命中；一个都搜不到时退回部分命中）。用 load_tools 加载命中的工具组或工具名。")]
    public ToolResult<string> SearchTools(
        [Description("关键词、工具名或分组名，如 git、commit、浏览器；多个词用空格分隔，如「子智能体 派发」")] string query)
        => ToolResult.Ok(planner.Search(query));

    /// <summary>按分组名或工具名加载工具，加载后本会话持续可用。</summary>
    /// <param name="query">分组名（如 git）或逗号分隔的工具名。</param>
    /// <returns>加载结果。</returns>
    [Description("加载工具组或指定工具，加载后本会话后续请求可直接调用。例如 load_tools(\"git\") 或 load_tools(\"GitCommitAsync,GitPushAsync\")。")]
    public ToolResult<string> LoadTools(
        [Description("工具组名（如 git、browser、retrieval）或逗号分隔的工具名")] string query)
        => ToolResult.Ok(planner.Load(query));
}

/// <summary>
/// 每次请求前把「核心 + 已加载」工具合并进 ChatOptions 的装饰器。
/// </summary>
/// <param name="inner">内层客户端（通常是 FunctionInvokingChatClient）。</param>
/// <param name="planner">延迟加载规划器。</param>
public sealed class DeferredToolChatClient(IChatClient inner, DeferredToolPlanner planner) : DelegatingChatClient(inner)
{
    /// <inheritdoc />
    public override Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var merged = (options ?? new ChatOptions()).Clone();
        merged.Tools = planner.BuildRequestTools(options?.Tools);
        return base.GetResponseAsync(messages, merged, cancellationToken);
    }

    /// <inheritdoc />
    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var merged = (options ?? new ChatOptions()).Clone();
        merged.Tools = planner.BuildRequestTools(options?.Tools);
        await foreach (var update in base.GetStreamingResponseAsync(messages, merged, cancellationToken).ConfigureAwait(false))
        {
            yield return update;
        }
    }
}