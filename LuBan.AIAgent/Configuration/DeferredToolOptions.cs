/****************************************************************************
  _           ____                ______                     __          __        _
 | |         |  _ \              |  ____|                    \ \        / /       | |
 | |     _   | |_) | __ _ _ __   | |__ _ __ __ _ _ __ ___   __\ \  /\  / /__ _ __| | __
 | |    | |  |  _ < / _` | '_ \  |  __| '__/ _` | '_ ` _ \ / _ \\ \/  \/ / _ \| '__|/ /
 | |____| |__| |_) | (_| | | | |_| |  | | | (_| | | | | | |  __/ \  /\  / (_) | |  |   <
 |______\__,_|____/ \__,_|_| |_(_)_|  |_|  \__,_|_| |_| |_|\___| \/  \/ \___/|_|  |_|\_\
 *Copyright @ yswenli All Rights Reserved.
 *CLR版本： .net10.0
 *命名空间：LuBan.AIAgent.Configuration
 *文件名： DeferredToolOptions
 *描述：工具延迟加载配置：核心工具常驻，其余工具按需加载
 *
 *****************************************************************************/
namespace LuBan.AIAgent.Configuration;

/// <summary>
/// 工具延迟加载配置。
/// </summary>
/// <remarks>
/// 全量工具 schema 是每轮请求的固定开销（实测 88 个工具约 3.7 万字符）。
/// 开启后只发核心工具 + 两个元工具（search_tools / load_tools），
/// 其余工具按组或按名加载到本会话后续请求。
/// </remarks>
public sealed class DeferredToolOptions
{
    /// <summary>
    /// 是否启用延迟加载。默认开启；需要全量工具时设为 false。
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// 常驻工具名（不区分大小写）。未在注册表中出现的名字会被忽略。
    /// </summary>
    /// <remarks>
    /// 默认覆盖日常任务最高频的读写、搜索、Shell、待办、交互、压缩、Skill、网页抓取与任务子智能体；
    /// Git / 浏览器 / 检索 / 记忆 / 编排 / MCP 管理 / 连接器等按需加载。
    /// </remarks>
    public string[] CoreTools { get; set; } =
    [
        "Read",
        // M.E.AI 会把方法名的 Async 后缀裁掉：这里必须写模型可见名
        "ReadSpreadsheet",
        "Write",
        "Edit",
        "MultiEdit",
        // 跨文件批量编辑：常驻，否则「一次改多个文件」要先 load_tools，反而多一次往返
        "BatchEdit",
        "LS",
        "Glob",
        "Grep",
        "Bash",
        "BashOutput",
        "KillShell",
        "TodoWrite",
        // 系统提示词明确要求「记住」时使用该工具；常驻避免模型先加载再保存
        "MemorySave",
        "AskUserQuestion",
        "CompactContext",
        "Skill",
        "WebFetch",
        // 任务子智能体（task sub-agent）：常驻以便所有预设下都能直接派发上下文隔离的子任务
        "TaskSubAgent"
    ];

    /// <summary>
    /// search_tools 单次最多返回的候选数（默认 8）。
    /// </summary>
    public int MaxSearchResults { get; set; } = 8;

    /// <summary>
    /// 工具目录单个分组说明的最大字符数（默认 60）。
    /// </summary>
    public int GroupDescriptionMaxChars { get; set; } = 60;

    /// <summary>
    /// 是否在系统提示词的工具目录中逐条列出延迟工具的名称与简短用途（默认 true）。
    /// 关闭时只列工具组，模型需通过 search_tools 发现具体工具名。
    /// </summary>
    public bool CatalogListTools { get; set; } = true;

    /// <summary>
    /// 工具目录中单条工具用途说明的最大字符数（默认 50）。
    /// </summary>
    public int CatalogDescriptionMaxChars { get; set; } = 50;

    /// <summary>
    /// 工具目录最多列出的工具条数（默认 128），超出部分提示用 search_tools 查询。
    /// </summary>
    public int CatalogMaxEntries { get; set; } = 128;
}