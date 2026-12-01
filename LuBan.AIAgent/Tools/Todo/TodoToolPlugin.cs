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
*文件名： TodoToolPlugin
*版本号： V1.0.0.0
*唯一标识：8c47f1a5-2e90-4d6b-8a13-7f5c9e0b6d32
*当前的用户域：WALLE
*创建人：yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/12/1
*描述：会话待办清单工具组插件
*
*****************************************************************************/

using Microsoft.Extensions.Options;

namespace LuBan.AIAgent.Tools.Todo;

/// <summary>
/// 会话待办清单工具组插件（非 opt-in，默认启用）。
/// </summary>
public class TodoToolPlugin : ILuBanToolPlugin
{
    private readonly TodoToolOptions _options;

    /// <summary>创建插件。</summary>
    /// <param name="options">Agent 配置（读取 <c>Tools:Todo</c>）。</param>
    public TodoToolPlugin(IOptions<LuBanAgentOptions> options)
    {
        _options = options.Value.Tools.Todo;
    }

    /// <inheritdoc />
    public string GroupName => TodoToolGroup.GroupName;

    /// <inheritdoc />
    public string? Description => "会话待办清单：整体覆盖式写入待办项，供界面展示进度";

    /// <inheritdoc />
    public bool IsEnabled(LuBanAgentOptions options) => options.Tools.Todo.Enabled;

    /// <inheritdoc />
    public IReadOnlyList<AIFunction> GetTools(DiContainer sp, ToolGroupOptions? toolsOptions = null)
    {
        var group = new TodoToolGroup();
        return
        [
            AIFunctionFactoryHelper.Create(
                group, nameof(TodoToolGroup.TodoWriteAsync), name: TodoToolGroup.ToolName),
        ];
    }
}