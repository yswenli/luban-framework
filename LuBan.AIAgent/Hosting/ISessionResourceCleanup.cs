/****************************************************************************
  _           ____                ______                     __          __        _
 | |         |  _ \              |  ____|                    \ \        / /       | |
 | |    _   _| |_) | __ _ _ __   | |__ _ __ __ _ _ __ ___   __\ \  /\  / /__  _ __| | __
 | |   | | | |  _ < / _` | '_ \  |  __| '__/ _` | '_ ` _ \ / _ \ \/  \/ / _ \| '__| |/ /
 | |___| |_| | |_) | (_| | | | |_| |  | | | (_| | | | | | |  __/\  /\  / (_) | |  |   <
 |______\__,_|____/ \__,_|_| |_(_)_|  |_|  \__,_|_| |_| |_|\___| \/  \/ \___/|_|  |_|\_\
*Copyright @ yswenli All Rights Reserved.
*CLR版本： .net10.0
*命名空间：LuBan.AIAgent.Hosting
*文件名： ISessionResourceCleanup
*描述：会话级外部资源的释放钩子（会话卸载/删除时终止进程与句柄）
*
*****************************************************************************/

namespace LuBan.AIAgent.Hosting;

/// <summary>
/// 会话级外部资源的释放钩子。
/// </summary>
/// <remarks>
/// <para>
/// 会话运行时卸载时（空闲回收、显式卸载）由 <see cref="SessionRuntime"/> 逐个调用。
/// 用于终止与单个会话绑定、但不随回合结束而终止的外部资源：后台 Shell 进程、浏览器面板服务等。
/// </para>
/// <para>
/// 实现从<b>会话作用域</b>解析，因此可以直接依赖 scoped 服务（如
/// <see cref="Abstractions.ISessionContext"/>）来还原该会话的隔离键；
/// 宿主注册多个实现即可，调用方按注册顺序逐个执行，单个实现抛异常不影响其它实现。
/// </para>
/// </remarks>
public interface ISessionResourceCleanup
{
    /// <summary>释放指定会话占用的外部资源。</summary>
    /// <param name="sessionId">会话标识。</param>
    void Cleanup(string sessionId);
}