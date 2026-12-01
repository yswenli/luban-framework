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
/// 会话待办清单工具实现。整体覆盖语义：每次调用以传入清单替换上一次结果。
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
    /// 覆盖式写入会话待办清单。
    /// </summary>
    /// <param name="todos">完整清单；空数组表示清空。</param>
    /// <returns>渲染后的清单文本（含完成计数）。</returns>
    [Description("整体覆盖会话待办清单，供用户界面展示进度。每次都必须传完整清单（不是增量）：完成一项后重发全部项并改其 status。空数组表示清空。")]
    public ToolResult<string> TodoWriteAsync(
        [Description("完整待办清单（整体覆盖上一次结果）。每项含 content、status、activeForm；空数组表示清空")] List<TodoItem>? todos = null)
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

        var builder = new StringBuilder();
        if (normalized.Count == 0)
        {
            builder.Append("待办清单已清空。");
            return ToolResult.Ok(builder.ToString(), "待办清单已清空");
        }

        var completed = normalized.Count(item => item.Status == StatusCompleted);
        builder.Append("待办清单（").Append(completed).Append('/').Append(normalized.Count).Append(" 已完成）：");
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