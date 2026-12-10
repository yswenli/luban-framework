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
 *文件名： AgentContextFootprint
 *描述：每次请求都随请求发送、但不属于会话历史的固定上下文开销
 *
 *****************************************************************************/
namespace LuBan.AIAgent.Hosting;

/// <summary>
/// 记录当前 Agent 的固定上下文开销：系统提示词与工具定义的 token 估算。
/// </summary>
/// <remarks>
/// 这两部分不在会话消息表里，压缩前的预算估算若只数历史正文，会低估一万到数万 token，
/// 导致「预检通过 → 请求超长失败 → 压缩 → 重跑」的整轮浪费。
/// 由 <see cref="LuBanAgentFactory"/> 在构建 Agent 时写入，宿主压缩器读取。
/// 会话作用域注册；Agent 重建（模型/工具/提示词变化）时覆盖为新值。
/// </remarks>
public sealed class AgentContextFootprint
{
    private int _instructionsTokens;
    private int _toolsTokens;

    /// <summary>是否已采集到固定开销（Agent 尚未构建时为 false）。</summary>
    public bool HasValue { get; private set; }

    /// <summary>系统提示词（含工作区说明、规则、AGENTS.md、Skill 目录）的 token 估算。</summary>
    public int InstructionsTokens => Volatile.Read(ref _instructionsTokens);

    /// <summary>全部工具名称、描述与 JSON schema 的 token 估算。</summary>
    public int ToolsTokens => Volatile.Read(ref _toolsTokens);

    /// <summary>固定上下文总 token 估算。</summary>
    public int TotalTokens => InstructionsTokens + ToolsTokens;

    /// <summary>
    /// 写入本次构建的固定开销。
    /// </summary>
    /// <param name="instructionsTokens">系统提示词 token 估算。</param>
    /// <param name="toolsTokens">工具定义 token 估算。</param>
    public void Set(int instructionsTokens, int toolsTokens)
    {
        Volatile.Write(ref _instructionsTokens, Math.Max(0, instructionsTokens));
        Volatile.Write(ref _toolsTokens, Math.Max(0, toolsTokens));
        HasValue = true;
    }
}