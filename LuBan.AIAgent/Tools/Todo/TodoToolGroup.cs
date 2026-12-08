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
*命名空间：LuBan.AIAgent.Tools.Todo
*文件名： TodoToolGroup
*版本号： V1.0.0.0
*唯一标识：e5b91c72-0d48-4a3f-b6e2-8c1f7d3a5e84
*当前的用户域：WALLE
*创建人：yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/12/1
*描述：会话待办清单工具实现（TodoWrite）
*
*****************************************************************************/

using System.ComponentModel;
using System.Text;

namespace LuBan.AIAgent.Tools.Todo;

/// <summary>
/// 单条待办项。
/// </summary>
public sealed class TodoItem
{
    /// <summary>待办内容（祈使句，如「补充单元测试」）。</summary>
    [Description("待办内容，祈使句，如「补充单元测试」")]
    public string Content { get; set; } = "";

    /// <summary>状态：pending / in_progress / completed。</summary>
    [Description("状态：pending（待处理）、in_progress（进行中）、completed（已完成）")]
    public string Status { get; set; } = "pending";

    /// <summary>进行中时的展示文案（如「正在补充单元测试」）；可省略。</summary>
    [Description("进行中时的展示文案（如「正在补充单元测试」）；非进行中可省略")]
    public string? ActiveForm { get; set; }
}

/// <summary>
/// 会话待办清单工具实现。默认整体覆盖语义：每次调用以传入清单替换上一次结果；
/// 传 <c>mode=merge</c> 时按内容合并，只需发送变更项。
/// </summary>
public class TodoToolGroup
{
    /// <summary>工具组名。</summary>
    public const string GroupName = "todo";

    /// <summary>对外暴露的工具名。</summary>
    public const string ToolName = "TodoWrite";

    private const string StatusPending = "pending";
    private const string StatusInProgress = "in_progress";
    private const string StatusCompleted = "completed";

    /// <summary>
    /// 各会话最近一次清单快照，供 <c>mode=merge</c> 合并基线。
    /// </summary>
    /// <remarks>
    /// 只是省 token 的缓存，丢失去不影响正确性（merge 会退化为按传入项重建）；
    /// 条目数设上限，避免多会话进程里无限增长。
    /// </remarks>
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, List<TodoItem>> _snapshots
        = new(StringComparer.Ordinal);

    private const int MaxSnapshotScopes = 200;

    private readonly Func<string?>? _scopeKeyProvider;

    /// <summary>创建待办工具组。</summary>
    /// <param name="scopeKeyProvider">会话标识提供者（用于 merge 基线隔离）；可为 null。</param>
    public TodoToolGroup(Func<string?>? scopeKeyProvider = null)
    {
        _scopeKeyProvider = scopeKeyProvider;
    }

    /// <summary>
    /// 写入会话待办清单：默认整体覆盖，<c>mode=merge</c> 时按内容合并。
    /// </summary>
    /// <param name="todos">待办项；replace 模式要求完整清单，merge 模式只需变更项。</param>
    /// <param name="mode">replace（默认）= 整体覆盖；merge = 与上次清单按 content 合并。</param>
    /// <param name="removeCompleted">merge 模式下是否顺便移除已完成项，默认 false。</param>
    /// <returns>渲染后的清单文本（含完成计数）。</returns>
    [Description("更新会话待办清单（供界面展示进度）。默认 replace：必须传完整清单；mode=merge 只传变更项（content 需与已有条目逐字一致才按状态更新，否则按新条目追加），长清单反复更新时更省 token。空数组 + replace 表示清空。")]
    public ToolResult<string> TodoWriteAsync(
        [Description("待办项列表。replace 模式为完整清单；merge 模式只需变更项。每项含 content、status、activeForm；空数组 + replace 表示清空")] List<TodoItem>? todos = null,
        [Description("更新模式：replace（默认，整体覆盖）或 merge（按 content 增量合并）")] string? mode = null,
        [Description("merge 模式下是否同时移除已完成项，默认 false")] bool removeCompleted = false)
    {
        var items = todos ?? [];
        var normalized = new List<(string Content, string Status, string? ActiveForm)>(items.Count);
        var unknownStatuses = new List<string>();

        foreach (var item in items)
        {
            if (item is null || string.IsNullOrWhiteSpace(item.Content))
            {
                return ToolResult.Fail<string>(
                    "待办内容不能为空：每一项都必须有 content；如需清空请传空数组。");
            }

            var status = NormalizeStatus(item.Status);
            if (status == StatusPending
                && !string.IsNullOrWhiteSpace(item.Status)
                && !IsKnownStatus(item.Status))
            {
                unknownStatuses.Add(item.Status.Trim());
            }

            normalized.Add((item.Content.Trim(), status, TextOrNull(item.ActiveForm)));
        }

        var isMerge = string.Equals(mode?.Trim(), "merge", StringComparison.OrdinalIgnoreCase);
        if (!isMerge && !string.Equals(mode?.Trim(), "replace", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(mode))
        {
            return ToolResult.Fail<string>($"未知的 mode「{mode}」：只支持 replace 或 merge。");
        }

        var merged = false;
        if (isMerge)
        {
            normalized = MergeWithSnapshot(normalized, removeCompleted);
            merged = true;
        }

        RememberSnapshot(normalized);

        var builder = new StringBuilder();
        if (normalized.Count == 0)
        {
            builder.Append("待办清单已清空。");
            return ToolResult.Ok(builder.ToString(), "待办清单已清空");
        }

        var completed = normalized.Count(item => item.Status == StatusCompleted);
        builder.Append("待办清单（").Append(completed).Append('/').Append(normalized.Count).Append(" 已完成");
        if (merged) builder.Append("，增量合并");
        builder.Append("）：");
        foreach (var item in normalized)
        {
            builder.AppendLine();
            builder.Append(item.Status switch
            {
                StatusCompleted => "- [x] ",
                StatusInProgress => "- [~] ",
                _ => "- [ ] ",
            });
            builder.Append(item.Content);
            if (item.Status == StatusInProgress && !string.IsNullOrWhiteSpace(item.ActiveForm))
            {
                builder.Append("（").Append(item.ActiveForm).Append('）');
            }
        }

        if (unknownStatuses.Count > 0)
        {
            builder.AppendLine();
            builder.Append("注意：以下状态值无法识别，已按 pending 处理：")
                .Append(string.Join("、", unknownStatuses.Distinct(StringComparer.OrdinalIgnoreCase)))
                .Append('。');
        }

        return ToolResult.Ok(
            builder.ToString(),
            $"待办已更新：{completed}/{normalized.Count} 已完成");
    }

    /// <summary>
    /// 以 content 为键把变更项合并到上次快照：命中则更新状态/activeForm，未命中则追加。
    /// </summary>
    private List<(string Content, string Status, string? ActiveForm)> MergeWithSnapshot(
        IReadOnlyList<(string Content, string Status, string? ActiveForm)> changes,
        bool removeCompleted)
    {
        var snapshot = _snapshots.GetValueOrDefault(ScopeKey()) ?? [];
        var result = new List<(string Content, string Status, string? ActiveForm)>(snapshot.Count + changes.Count);

        // 旧项在前保持原顺序：界面上的进度条不会因为合并而跳动
        foreach (var old in snapshot)
        {
            if (removeCompleted && NormalizeStatus(old.Status) == StatusCompleted) continue;
            var change = changes.FirstOrDefault(c => string.Equals(c.Content, old.Content, StringComparison.OrdinalIgnoreCase));
            result.Add(change.Content == null ? (old.Content, NormalizeStatus(old.Status), TextOrNull(old.ActiveForm)) : change);
        }

        foreach (var change in changes)
        {
            if (result.Any(r => string.Equals(r.Content, change.Content, StringComparison.OrdinalIgnoreCase))) continue;
            result.Add(change);
        }

        return result;
    }

    private void RememberSnapshot(IReadOnlyList<(string Content, string Status, string? ActiveForm)> items)
    {
        var snapshot = items
            .Select(i => new TodoItem { Content = i.Content, Status = i.Status, ActiveForm = i.ActiveForm })
            .ToList();

        var key = ScopeKey();
        if (snapshot.Count == 0)
        {
            _snapshots.TryRemove(key, out _);
            return;
        }

        if (!_snapshots.ContainsKey(key) && _snapshots.Count >= MaxSnapshotScopes)
        {
            // 只丢缓存，不影响正确性：下一次 merge 退化为按传入项重建
            _snapshots.Clear();
        }

        _snapshots[key] = snapshot;
    }

    private string ScopeKey()
    {
        var key = _scopeKeyProvider?.Invoke();
        return string.IsNullOrWhiteSpace(key) ? string.Empty : key;
    }

    private static string NormalizeStatus(string? status)
        => status?.Trim().ToLowerInvariant() switch
        {
            StatusCompleted or "done" or "complete" => StatusCompleted,
            StatusInProgress or "in-progress" or "inprogress" or "doing" => StatusInProgress,
            _ => StatusPending,
        };

    private static bool IsKnownStatus(string status)
        => status.Trim().ToLowerInvariant() is
            StatusPending or StatusInProgress or StatusCompleted
            or "done" or "complete" or "in-progress" or "inprogress" or "doing" or "todo";

    private static string? TextOrNull(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}