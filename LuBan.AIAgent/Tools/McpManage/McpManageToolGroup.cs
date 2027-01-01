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
*命名空间：LuBan.AIAgent.Tools.McpManage
*文件名： McpManageToolGroup
*版本号： V1.0.0.0
*唯一标识：c5733fa1-c3ea-40a0-b98a-37dde8c9e90e
*当前的用户域：WALLE
*创建人：yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/10/14
*描述：MCP 管理工具实现（WriteMcpServerAsync / DeleteMcpServerAsync / TestMcpServerAsync）
*
*=================================================
*修改标记
*修改时间：2026/10/29
*修改人： yswenli
*版本号： V1.0.0.1
*描述：写/删接入 IToolConfirmationService（Default/AcceptEdits 必确认、Plan 记计划）；
*      workspaceRoot 改可选并由宿主工作区兜底；command/args/transport 等改可选；补 [Description]
*
*修改时间：2026/10/29
*修改人： yswenli
*版本号： V1.0.0.2
*描述：删除路径补 MCP 名称合法性校验（防 .. 越界删除）；确认弹窗补启动参数；
*      ResolveWorkspaceRoot/ConfirmOrBlockAsync 收敛到 ManageToolSupport；
*      workspaceRoot 相对路径锚定后必须仍在宿主工作区内（防跨用户穿越）
*
*修改时间：2026/10/29
*修改人： yswenli
*版本号： V1.0.0.3
*描述：新增 requireWorkspaceContainment 开关，隔离宿主下绝对路径也不得越出宿主工作区
*
*****************************************************************************/

namespace LuBan.AIAgent.Tools.McpManage;

/// <summary>
/// MCP 管理工具实现。
/// </summary>
/// <remarks>
/// <see cref="WriteMcpServerAsync"/> / <see cref="DeleteMcpServerAsync"/> 属"有副作用且需用户知情"的操作，
/// 落盘前与 <c>FileSystemToolGroup</c> 一致调用 <see cref="IToolConfirmationService.EvaluateAsync"/>：
/// Default / AcceptEdits 必弹确认，Plan 模式记计划不执行，BypassPermissions 放行。
/// 对外工具名（<see cref="WriteToolName"/> 等）去掉 <c>Async</c> 后缀，确认判定也用同一名称，
/// 与 <see cref="ToolConfirmationService"/> 内置 <c>AlwaysConfirmTools</c> 对齐；C# 方法名仅是内部实现。
/// <para>
/// <see cref="TestMcpServerAsync"/> 不落盘、不删除，仅试连一次，故不做确认。
/// </para>
/// </remarks>
public class McpManageToolGroup
{
    /// <summary>写入工具对外名称（AIFunction.Name，不带 Async 后缀）。</summary>
    public const string WriteToolName = "WriteMcpServer";

    /// <summary>删除工具对外名称（AIFunction.Name，不带 Async 后缀）。</summary>
    public const string DeleteToolName = "DeleteMcpServer";

    /// <summary>试连工具对外名称（AIFunction.Name，不带 Async 后缀）。</summary>
    public const string TestToolName = "TestMcpServer";

    private readonly MCPRegistry _registry;
    private readonly McpManageToolOptions _options;
    private readonly McpOptions _mcpOptions;
    private readonly IMcpConfigValueResolver _resolver;
    private readonly IToolConfirmationService? _confirmationService;
    private readonly Func<string?>? _defaultWorkspaceRoot;
    private readonly bool _requireWorkspaceContainment;
    private readonly ICapabilityWriter _writer;

    /// <summary>
    /// 注入 MCP 注册表、管理工具选项与热重载依赖。
    /// </summary>
    /// <param name="registry">MCP 客户端注册表。</param>
    /// <param name="options">MCP 管理工具的行为选项。</param>
    /// <param name="mcpOptions">MCP 全局选项。</param>
    /// <param name="reloadTrigger">配置写入后的热重载触发器，可为 null。</param>
    /// <param name="resolver">配置值（含凭据引用）解析器，缺省用空实现。</param>
    /// <param name="confirmationService">工具调用确认服务；为 null 表示不做确认（仅供程序化直调，宿主插件必须传入）。</param>
    /// <param name="defaultWorkspaceRoot">工作区根提供者（惰性求值）；工具参数省略 workspaceRoot 时用它兜底。</param>
    /// <param name="requireWorkspaceContainment">
    /// 是否要求 workspaceRoot（含绝对路径）必须落在宿主工作区内；宿主开启按用户隔离时必须传 true。
    /// </param>
    /// <param name="writer">能力写入器；为 null 时按文件实现（与重构前行为一致）。</param>
    public McpManageToolGroup(
        MCPRegistry registry,
        McpManageToolOptions options,
        McpOptions mcpOptions,
        IAgentReloadTrigger? reloadTrigger = null,
        IMcpConfigValueResolver? resolver = null,
        IToolConfirmationService? confirmationService = null,
        Func<string?>? defaultWorkspaceRoot = null,
        bool requireWorkspaceContainment = false,
        ICapabilityWriter? writer = null)
    {
        _registry = registry;
        _options = options;
        _mcpOptions = mcpOptions;
        _resolver = resolver ?? NullMcpConfigValueResolver.Instance;
        _confirmationService = confirmationService;
        _defaultWorkspaceRoot = defaultWorkspaceRoot;
        _requireWorkspaceContainment = requireWorkspaceContainment;
        _writer = writer ?? new FileCapabilityWriter(null, registry, reloadTrigger);
    }

    /// <summary>
    /// 创建或覆盖工作区级 MCP 服务器配置。
    /// </summary>
    /// <remarks>
    /// <para>
    /// <paramref name="transport"/> 决定必填项：<c>stdio</c> 需 <paramref name="command"/>；
    /// <c>http</c>（Streamable HTTP）/ <c>sse</c> 需 <paramref name="url"/>。
    /// </para>
    /// <para>
    /// <paramref name="headers"/> / <paramref name="environment"/> 的值支持凭据引用
    /// <c>$credential:&lt;凭据键&gt;</c>，也允许明文。
    /// </para>
    /// </remarks>
    /// <param name="name">MCP 服务器名称（即配置文件名）。</param>
    /// <param name="command">stdio 传输的启动命令。</param>
    /// <param name="args">启动命令参数。</param>
    /// <param name="transport">传输方式：stdio / http / sse。</param>
    /// <param name="description">说明。</param>
    /// <param name="overwrite">是否覆盖同名配置；省略等同 false。</param>
    /// <param name="workspaceRoot">工作区根目录；省略时使用宿主当前工作区。</param>
    /// <param name="url">http / sse 的 URL。</param>
    /// <param name="headers">HTTP 头；值支持 <c>$credential:&lt;键&gt;</c>。</param>
    /// <param name="environment">stdio 环境变量；值支持 <c>$credential:&lt;键&gt;</c>。</param>
    /// <returns>写入结果。</returns>
    [Description("创建/覆盖一个 MCP 配置（下一轮生效；写入前确认）。落点由宿主能力存储决定：桌面端写 .luban-agent/mcps/<name>.json，服务端写入能力库。stdio 需 command，http/sse 需 url；敏感值用 $credential:<键>，禁止明文令牌。")]
    public async Task<ToolResult<string>> WriteMcpServerAsync(
        [Description("服务器名/配置文件名，不能含路径分隔符或 ..")]
        string name,
        [Description("stdio 启动命令，如 npx")]
        string? command = null,
        [Description("启动参数 JSON 数组")]
        string[]? args = null,
        [Description("传输方式：stdio（默认）/ http / sse")]
        string? transport = null,
        [Description("用途说明（可选）")]
        string? description = null,
        [Description("已存在时需 true 才覆盖（默认 false）")]
        bool overwrite = false,
        [Description("工作区根；省略用当前工作区")]
        string? workspaceRoot = null,
        [Description("http/sse 的 URL（stdio 忽略）")]
        string? url = null,
        [Description("HTTP 头；敏感值用 $credential:<键>")]
        Dictionary<string, string>? headers = null,
        [Description("stdio 环境变量；敏感值用 $credential:<键>")]
        Dictionary<string, string>? environment = null)
    {
        var normalizedTransport = NormalizeTransport(transport);

        if (string.IsNullOrWhiteSpace(name))
            return ToolResult.Fail<string>("MCP 名称不能为空。");

        if (!IsValidFileName(name))
            return ToolResult.Fail<string>("MCP 名称不能包含路径分隔符或非法文件名字符。");

        if (string.IsNullOrWhiteSpace(url) && string.IsNullOrWhiteSpace(command))
            return ToolResult.Fail<string>("必须提供启动命令（stdio）或 URL（http/sse）。");

        if (normalizedTransport == "stdio" && string.IsNullOrWhiteSpace(command))
            return ToolResult.Fail<string>("stdio 传输必须提供启动命令。");

        if (normalizedTransport is "http" or "sse" && string.IsNullOrWhiteSpace(url))
            return ToolResult.Fail<string>($"{normalizedTransport} 传输必须提供 URL。");

        var config = new McpServerConfig
        {
            Name = name,
            Command = command ?? "",
            Args = args?.ToList() ?? new List<string>(),
            Transport = normalizedTransport,
            Url = url ?? "",
            Headers = headers is null ? new Dictionary<string, string>() : new Dictionary<string, string>(headers),
            Environment = environment is null ? new Dictionary<string, string>() : new Dictionary<string, string>(environment),
            Description = description ?? "",
            Enabled = true
        };

        return await WriteConfigAsync(config, overwrite, workspaceRoot, confirmWrite: true).ConfigureAwait(false);
    }

    /// <summary>
    /// 写入 MCP 配置（程序化入口；与工具入口共用校验与落盘逻辑）。
    /// </summary>
    /// <param name="config">配置。</param>
    /// <param name="overwrite">是否允许覆盖同名配置。</param>
    /// <param name="workspaceRoot">工作区根目录；省略时使用宿主当前工作区。</param>
    /// <param name="confirmWrite">是否走工具确认（工具入口为 true；程序化调用默认 false）。</param>
    /// <returns>写入结果（配置文件的绝对路径）。</returns>
    public async Task<ToolResult<string>> WriteConfigAsync(
        McpServerConfig config, bool overwrite, string? workspaceRoot = null, bool confirmWrite = false)
    {
        ArgumentNullException.ThrowIfNull(config);

        if (string.IsNullOrWhiteSpace(config.Name))
            return ToolResult.Fail<string>("MCP 名称不能为空。");

        if (!IsValidFileName(config.Name))
            return ToolResult.Fail<string>("MCP 名称不能包含路径分隔符或非法文件名字符。");

        // 内置名称不可覆盖
        if (_registry.IsBuiltin(config.Name))
            return ToolResult.Fail<string>($"MCP '{config.Name}' 为内置保留，不可覆盖。");

        var securityError = McpConfigSecurityValidator.Validate(config);
        if (securityError is not null)
            return ToolResult.Fail<string>(securityError);

        var existing = _registry.Get(config.Name);
        if (existing != null && !overwrite)
            return ToolResult.Fail<string>($"MCP '{config.Name}' 已存在，需设置 overwrite=true 覆盖。");

        string? root = null;
        if (_writer.RequiresWorkspaceRoot)
        {
            var (resolvedRoot, rootError) = ManageToolSupport.ResolveWorkspaceRoot(
                workspaceRoot, _defaultWorkspaceRoot, _requireWorkspaceContainment);
            if (rootError is not null)
                return ToolResult.Fail<string>(rootError);

            if (resolvedRoot is null)
                return ToolResult.Fail<string>("未获取到工作区根目录，无法写入 MCP 配置。请传入 workspaceRoot，或确认宿主已设置工作区。");

            root = resolvedRoot;
        }

        if (confirmWrite)
        {
            // 写操作需确认（Default / AcceptEdits 必确认；Plan 记计划；Bypass 放行）
            if (await ManageToolSupport.ConfirmOrBlockAsync(_confirmationService, WriteToolName,
                    root is null ? $"mcp:{config.Name}" : Path.Combine(root, ".luban-agent", "mcps", $"{config.Name}.json"),
                    new Dictionary<string, object?>
                    {
                        ["name"] = config.Name,
                        ["transport"] = config.Transport,
                        ["command"] = config.Command,
                        // 数组直接塞进弹窗只会显示类型名，展开成可读命令行
                        ["args"] = config.Args.Count == 0 ? null : string.Join(" ", config.Args),
                        ["url"] = config.Url,
                        ["overwrite"] = overwrite
                    }).ConfigureAwait(false) is { } blocked)
            {
                return blocked;
            }
        }

        return await _writer.WriteMcpServerAsync(config, overwrite, root).ConfigureAwait(false);
    }

    /// <summary>
    /// 删除工作区级 MCP 服务器配置。
    /// </summary>
    /// <param name="name">MCP 名称。</param>
    /// <param name="workspaceRoot">工作区根目录；省略时使用宿主当前工作区。</param>
    /// <returns>删除结果。</returns>
    [Description("删除一个 MCP 配置（下一轮对话生效）。落点由宿主能力存储决定：桌面端删 .luban-agent/mcps/<name>.json，服务端删能力库条目。删除前会请求用户确认；内置 MCP 不可删除。")]
    public async Task<ToolResult<string>> DeleteMcpServerAsync(
        [Description("要删除的 MCP 服务器名称（对应配置文件名）")]
        string name,
        [Description("工作区根目录；省略时使用宿主当前工作区（推荐省略），相对路径不得越出宿主工作区")]
        string? workspaceRoot = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            return ToolResult.Fail<string>("MCP 名称不能为空。");

        if (!IsValidFileName(name))
            return ToolResult.Fail<string>("MCP 名称不能包含路径分隔符或非法文件名字符。");

        if (_registry.IsBuiltin(name))
            return ToolResult.Fail<string>($"MCP '{name}' 为内置，不可删除。");

        string? root = null;
        if (_writer.RequiresWorkspaceRoot)
        {
            var (resolvedRoot, rootError) = ManageToolSupport.ResolveWorkspaceRoot(
                workspaceRoot, _defaultWorkspaceRoot, _requireWorkspaceContainment);
            if (rootError is not null)
                return ToolResult.Fail<string>(rootError);

            if (resolvedRoot is null)
                return ToolResult.Fail<string>("未获取到工作区根目录，无法删除 MCP 配置。请传入 workspaceRoot，或确认宿主已设置工作区。");

            root = resolvedRoot;
        }

        var configFile = root is null ? $"mcp:{name}" : Path.Combine(root, ".luban-agent", "mcps", $"{name}.json");
        if (root is not null && !File.Exists(configFile))
            return ToolResult.Fail<string>($"MCP '{name}' 配置文件不存在。");

        // 删除操作始终需要确认
        if (await ManageToolSupport.ConfirmOrBlockAsync(_confirmationService, DeleteToolName, configFile,
                new Dictionary<string, object?>
                {
                    ["name"] = name
                }).ConfigureAwait(false) is { } blocked)
        {
            return blocked;
        }

        return await _writer.DeleteMcpServerAsync(name, root).ConfigureAwait(false);
    }

    /// <summary>
    /// 测试 MCP 服务器连接（不持久化、不写配置）。
    /// </summary>
    /// <param name="command">stdio 启动命令。</param>
    /// <param name="args">启动命令参数。</param>
    /// <param name="transport">传输方式：stdio / http / sse。</param>
    /// <param name="timeoutSeconds">连接超时秒数；省略或 ≤0 时用全局 MCP 超时。</param>
    /// <param name="url">http / sse 的 URL。</param>
    /// <param name="headers">HTTP 头；值支持 <c>$credential:&lt;键&gt;</c>。</param>
    /// <param name="environment">stdio 环境变量；值支持 <c>$credential:&lt;键&gt;</c>。</param>
    /// <returns>测试结果。</returns>
    [Description("试连一个 MCP 服务器并返回是否连通、发现多少工具。只做连通性验证，不写入配置、不产生持久副作用，因此无需用户确认。写入配置请改用 WriteMcpServer。")]
    public async Task<ToolResult<McpTestResult>> TestMcpServerAsync(
        [Description("stdio 传输的启动命令，如 npx；http/sse 传输可省略")]
        string? command = null,
        [Description("启动命令参数")]
        string[]? args = null,
        [Description("传输方式：stdio（默认）/ http / sse")]
        string? transport = null,
        [Description("连接超时秒数；省略或 ≤0 时使用全局 MCP 超时配置")]
        int timeoutSeconds = 0,
        [Description("http / sse 传输的服务器 URL（stdio 传输忽略）")]
        string? url = null,
        [Description("HTTP 头；值必须用 $credential:<键> 引用，禁止明文令牌")]
        Dictionary<string, string>? headers = null,
        [Description("stdio 进程环境变量；值必须用 $credential:<键> 引用，禁止明文令牌")]
        Dictionary<string, string>? environment = null)
    {
        var normalizedTransport = NormalizeTransport(transport);

        if (normalizedTransport == "stdio" && string.IsNullOrWhiteSpace(command))
            return ToolResult.Fail<McpTestResult>("stdio 传输必须提供启动命令。");

        if (normalizedTransport is "http" or "sse" && string.IsNullOrWhiteSpace(url))
            return ToolResult.Fail<McpTestResult>($"{normalizedTransport} 传输必须提供 URL。");

        var config = new McpServerConfig
        {
            Name = "test-mcp",
            Command = command ?? "",
            Args = args?.ToList() ?? new List<string>(),
            Transport = normalizedTransport,
            Url = url ?? "",
            Headers = headers is null ? new Dictionary<string, string>() : new Dictionary<string, string>(headers),
            Environment = environment is null ? new Dictionary<string, string>() : new Dictionary<string, string>(environment),
            Enabled = true
        };

        var client = MCPClientFactory.Create(config, _resolver);

        try
        {
            var cts = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds > 0 ? timeoutSeconds : _mcpOptions.ConnectTimeoutSeconds));
            var connected = await client.ConnectAsync(cts.Token);

            var result = new McpTestResult { Connected = connected };

            if (connected)
            {
                try
                {
                    var tools = await client.ListToolsAsync(cts.Token);
                    result.ToolCount = tools.Count();
                    result.Message = $"连接成功，发现 {result.ToolCount} 个工具。";
                }
                catch
                {
                    result.Message = "连接成功，但获取工具列表失败。";
                }
            }
            else
            {
                result.Message = "连接失败（进程未启动或超时）。";
            }

            return ToolResult.Ok(result, result.Message);
        }
        catch (Exception ex)
        {
            return ToolResult.Fail<McpTestResult>($"测试失败: {ex.Message}");
        }
        finally
        {
            if (client is IDisposable d)
            {
                try { if (client.IsConnected) await client.DisconnectAsync(); }
                catch { }
                d.Dispose();
            }
        }
    }

    /// <summary>
    /// 归一化传输方式：空值视为 <c>stdio</c>，其余小写化。
    /// </summary>
    /// <param name="transport">原始传输方式。</param>
    /// <returns>归一化后的传输方式。</returns>
    private static string NormalizeTransport(string? transport)
        => string.IsNullOrWhiteSpace(transport) ? "stdio" : transport.Trim().ToLowerInvariant();

    /// <summary>
    /// 校验名称可作为配置文件名（防路径穿越）。
    /// </summary>
    /// <param name="name">MCP 名称。</param>
    /// <returns>合法返回 <c>true</c>。</returns>
    private static bool IsValidFileName(string name)
        => name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0
           && !name.Contains("..", StringComparison.Ordinal);
}

/// <summary>MCP 测试结果。</summary>
public class McpTestResult
{
    /// <summary>是否连接成功。</summary>
    public bool Connected { get; set; }
    /// <summary>发现的工具数量。</summary>
    public int ToolCount { get; set; }
    /// <summary>结果消息。</summary>
    public string Message { get; set; } = "";
}