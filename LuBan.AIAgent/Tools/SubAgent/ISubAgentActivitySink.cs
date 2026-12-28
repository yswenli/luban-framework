/****************************************************************************
  _           ____                ______                     __          __        _
 | |         |  _ \              |  ____|                    \ \        / /       | |
 | |    _   _| |_) | __ _ _ __   | |__ _ __ __ _ _ __ ___   __\ \  /\  / /__ _ __| | __
 | |   | | | |  _ < / _` | '_ \  |  __| '__/ _` | '_ ` _ \ / _ \ \/  \/ / _ \| '__| |/ /
 | |___| |_| | |_) | (_| | | | |_| |  | | | (_| | | | | | |  __/\  /\  / (_) | |  |   <
 |______\__,_|____/ \__,_|_|_(_)_|  |_|  \__,_|_| |_| |_|\___| \/  \/ \___/|_|  |_|\_\
*Copyright @ yswenli All Rights Reserved.
*CLR版本： .net10.0
*命名空间：LuBan.AIAgent.Tools.SubAgent
*文件名： ISubAgentActivitySink
*描述：任务子智能体（TaskSubAgent）活动出口：把子智能体执行期的思考/正文/工具调用实时交给宿主界面
*
*****************************************************************************/

using LuBan.AIAgent.Orchestration.Models;

namespace LuBan.AIAgent.Tools.SubAgent;

/// <summary>
/// 任务子智能体（TaskSubAgent）活动出口。
/// </summary>
/// <remarks>
/// <para>
/// 与编排的 IOrchestrationProgressSink 分开：Task 是主智能体直接派发的独立子智能体，
/// 没有 DAG 节点与依赖，界面按「派发它的那次 TaskSubAgent 工具调用」归组。
/// </para>
/// <para>
/// 默认注册 no-op 实现；宿主可替换为可订阅实现，把子智能体的活动实时显示出来。
/// </para>
/// </remarks>
public interface ISubAgentActivitySink
{
    /// <summary>
    /// 上报一条子智能体活动。
    /// </summary>
    /// <param name="callId">派发该子智能体的 TaskSubAgent 工具调用标识；无法取得时为空串。</param>
    /// <param name="activity">活动条目（思考/正文/工具调用/工具结果）。</param>
    void Publish(string callId, NodeActivityItem activity);
}

/// <summary>
/// 空实现：不展示子智能体活动的宿主（CLI、测试）直接丢弃。
/// </summary>
public sealed class NullSubAgentActivitySink : ISubAgentActivitySink
{
    /// <inheritdoc />
    public void Publish(string callId, NodeActivityItem activity)
    {
    }
}