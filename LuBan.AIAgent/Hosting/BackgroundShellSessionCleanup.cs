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
*文件名： BackgroundShellSessionCleanup
*描述：会话卸载时终止该会话启动的后台 Shell 进程
*
*****************************************************************************/

namespace LuBan.AIAgent.Hosting;

/// <summary>
/// 会话卸载时终止该会话启动的后台 Shell 进程。
/// </summary>
/// <remarks>
/// 后台进程不挂回合令牌，只要不显式 <c>KillShell</c> 就一直活到宿主退出；
/// 会话删除或空闲卸载后若不在这里回收，会逐渐占满进程级配额，
/// 而模型看不到别的会话的 <c>shellId</c>，届时连「结束不用的进程」都做不到。
/// </remarks>
public sealed class BackgroundShellSessionCleanup : ISessionResourceCleanup
{
    private readonly BackgroundShellRegistry? _registry;

    /// <summary>创建清理钩子。</summary>
    /// <param name="registry">后台 Shell 注册表（进程级单例）；未注册脚本工具时为 null，此时无事可做。</param>
    public BackgroundShellSessionCleanup(BackgroundShellRegistry? registry = null)
    {
        _registry = registry;
    }

    /// <inheritdoc />
    public void Cleanup(string sessionId)
    {
        if (_registry is null) return;

        var killed = _registry.KillSession(sessionId);
        if (killed > 0)
        {
            Logger.Info($"会话卸载：已终止 {killed} 个后台进程（会话 {sessionId}）");
        }
    }
}