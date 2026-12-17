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
*命名空间：LuBan.AIAgent.Configuration
*文件名： TaskToolOptions
*版本号： V1.0.0.0
*唯一标识：9f3c6b1e-4a2d-4c8e-9a71-2f5d8c3b7e10
*当前的用户域：WALLE
*创建人：yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/12/1
*描述：子代理派发工具组配置
*
*****************************************************************************/

namespace LuBan.AIAgent.Configuration;

/// <summary>
/// 子代理派发工具组配置。绑定到 <c>LuBanAgent:Tools:Task</c>。
/// </summary>
public class TaskToolOptions
{
    /// <summary>是否启用子代理派发工具组。</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// 子代理结果返回给主代理的字符上限；超出部分截断并在末尾标注原始长度。
    /// 防止一次派发把主代理的上下文窗口占满。
    /// </summary>
    public int MaxResultCharacters { get; set; } = 20000;

    /// <summary>子代理与主代理共用的默认模型调用轮次上限。</summary>
    public const int DefaultMaxIterations = 5000;

    /// <summary>主代理通过 Task 工具建议 maxIterations 时的默认硬上限，与主代理轮次上限一致。</summary>
    public const int DefaultMaxIterationsCeiling = 5000;

    /// <summary>
    /// 单次子代理任务允许的最大模型调用轮次（大于 0 生效，默认 5000，与主代理一致）。
    /// 超限时中止子代理并返回明确失败信息，避免长任务因预算过小反复失败。
    /// </summary>
    public int MaxIterations { get; set; } = DefaultMaxIterations;

    /// <summary>
    /// 主代理通过 Task 工具建议 maxIterations 时的服务端硬上限（默认 5000，与主代理一致）。
    /// 模型建议值只会被钳制到 [5, 上限] 内，不能突破此上限。
    /// </summary>
    public int MaxIterationsCeiling { get; set; } = DefaultMaxIterationsCeiling;

    /// <summary>
    /// 单次子代理任务的最长执行时间（秒，大于 0 生效，默认 1800）。
    /// 超时会中止子代理及其在途工具调用；0 或负数表示不限制。
    /// </summary>
    public int TimeoutSeconds { get; set; } = 1800;
}