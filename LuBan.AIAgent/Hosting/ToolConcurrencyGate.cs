/****************************************************************************
  _           _                 _                _____                    _
 | |         | |               | |              / ____|                  (_)
 | |     __ _| |__  _   _  __ _| |       __ _  | (___   ___ _ __ ___  __ _ _ _ __
 | |    / _` | '_ \| | | |/ _` | |      / _` |  \___ \ / __| '__/ _ \/ _` | | '_ \
 | |___| (_| | |_) | |_| | (_| | |____ | (_| |  ____) | (__| | |  __/ (_| | | | | |
 |______\__,_|_.__/ \__,_|\__,_|______| \__,_| |_____/ \___|_|  \___|\__,_|_|_| |_|
*Copyright @ yswenli All Rights Reserved.
*CLR版本： .net10.0
*机器名称：WALLE
*公司名称：Walle
*命名空间：LuBan.AIAgent.Hosting
*文件名： ToolConcurrencyGate
*版本号： V1.0.0.0
*唯一标识：新建
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/12/10
*描述：文件类工具串行闸门。模型同一轮里可以并发调用工具（AllowConcurrentInvocation），
*      但文件系统、脚本与 Git 共享同一份磁盘资源：并发读写会读到串的内容、写丢更新、
*      抢 .git/index.lock。这里按工作区根给这几类工具排队，其他工具（尤其 TaskSubAgent）
*      保持并发。
*
*****************************************************************************/

namespace LuBan.AIAgent.Hosting;

/// <summary>
/// 工具并发策略：判断某个工具是否必须与其他文件类工具串行。
/// </summary>
public static class ToolConcurrencyPolicy
{
    /// <summary>
    /// 需要按工作区串行的工具名（大小写不敏感）。
    /// </summary>
    /// <remarks>
    /// 文件系统工具用的是对外名称（AIFunction.Name），不是 C# 方法名；
    /// 脚本与 Git 工具数量多且以固定前缀/固定名暴露，另在 <see cref="RequiresSerialization"/> 中判断。
    /// </remarks>
    private static readonly HashSet<string> FileSystemTools = new(StringComparer.OrdinalIgnoreCase)
    {
        "Read", "ReadSpreadsheet", "Write", "Edit", "MultiEdit", "BatchEdit",
        "LS", "Glob", "Grep", "GetWorkspaceOverview",
        "DeleteFile", "DeleteDirectory", "CreateDirectory",
        "CopyFile", "MoveFile", "GetFileInfo"
    };

    /// <summary>
    /// 脚本工具：Bash 及其后台输出/终止入口，以及 Lua/Python 脚本。
    /// </summary>
    private static readonly HashSet<string> ScriptTools = new(StringComparer.OrdinalIgnoreCase)
    {
        "Bash", "BashOutput", "KillShell", "RunLua", "RunPython"
    };

    /// <summary>
    /// 不叫 Git 前缀、但同样操作 .git 目录的 worktree 工具。
    /// </summary>
    private static readonly HashSet<string> WorktreeTools = new(StringComparer.OrdinalIgnoreCase)
    {
        "EnterWorktree", "FinishWorktree", "AbandonWorktree", "WorktreeStatus"
    };

    /// <summary>
    /// 该工具是否需要与同工作区的其他文件类工具串行执行。
    /// </summary>
    /// <param name="toolName">对外工具名（<see cref="AITool.Name"/>）。</param>
    /// <returns>需要串行返回 true。</returns>
    public static bool RequiresSerialization(string? toolName)
    {
        if (string.IsNullOrWhiteSpace(toolName)) return false;

        return FileSystemTools.Contains(toolName)
            || ScriptTools.Contains(toolName)
            || WorktreeTools.Contains(toolName)
            || toolName.StartsWith("Git", StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>
/// 按资源（工作区根）分流的异步串行闸门。
/// </summary>
/// <remarks>
/// 不同工作区的工具调用互不阻塞；同一工作区内的文件类工具一次只放行一个。
/// 租约必须 Dispose，异常/取消路径同样通过 using 释放。
/// </remarks>
public static class ToolConcurrencyGate
{
    /// <summary>每个资源键一把闸门；进程内共享，子智能体与主智能体命中同一把。</summary>
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> Gates =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// 获取指定资源的执行租约；被其他文件类工具占用时异步等待。
    /// </summary>
    /// <param name="resourceKey">资源键（通常是工作区根；为空时退化到会话或进程级）。</param>
    /// <param name="cancellationToken">取消令牌；等待期间可被用户停止。</param>
    /// <returns>释放后交还闸门的租约。</returns>
    public static async ValueTask<IDisposable> AcquireAsync(string? resourceKey, CancellationToken cancellationToken)
    {
        var key = Normalize(resourceKey);
        var gate = Gates.GetOrAdd(key, static _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        return new Lease(gate);
    }

    /// <summary>把资源键规范化为稳定的比较键。</summary>
    private static string Normalize(string? resourceKey)
    {
        if (string.IsNullOrWhiteSpace(resourceKey)) return "default";

        try
        {
            return Path.TrimEndingDirectorySeparator(Path.GetFullPath(resourceKey));
        }
        catch
        {
            // 非法路径不阻断工具执行：退化为大小写不敏感的原始键
            return Path.TrimEndingDirectorySeparator(resourceKey);
        }
    }

    /// <summary>闸门租约：释放时只归还一次。</summary>
    private sealed class Lease : IDisposable
    {
        private SemaphoreSlim? _gate;

        public Lease(SemaphoreSlim gate) => _gate = gate;

        public void Dispose()
        {
            var gate = Interlocked.Exchange(ref _gate, null);
            gate?.Release();
        }
    }
}