/****************************************************************************
  _           ____                ______                     __          __        _
 | |         |  _ \              |  ____|                    \ \        / /       | |
 | |    _   _| |_) | __ _ _ __   | |__ _ __ __ _ _ __ ___   __\ \  /\  / /__ _ __| | __
 | |   | | | |  _ < / _` | '_ \  |  __| '__/ _` | '_ ` _ \ / _ \ \/  \/ / _ \| '__| |/ /
 | |___| |_| | |_) | (_| | | | |_| |  | | | (_| | | | | | |  __/\  /\  / (_) | |  |   <
 |______\__,_|____/ \__,_|_| |_(_)_|  |_|  \__,_|_| |_| |_|\___| \/  \/ \___/|_|  |_|\_\
*Copyright @ yswenli All Rights Reserved.
*CLR版本： .net10.0
*机器名称：WALLE
*命名空间：LuBan.AIAgent.Tools.Git
*文件名： IGitProcessEnvironmentProvider
*版本号： V1.0.0.0
*唯一标识：新建
*当前的用户域：WALLE
*创建人：yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/12/11
*描述：git 工具网络命令的可选进程环境注入契约（宿主按会话用户提供一次性凭据配置）
*
*****************************************************************************/

namespace LuBan.AIAgent.Tools.Git;

/// <summary>
/// git 网络命令的宿主上下文。
/// </summary>
/// <param name="UserId">会话归属的用户标识；未归属用户时为 null。</param>
/// <param name="WorkingDirectory">命令执行目录（仓库根）。</param>
/// <param name="Remote">命令显式指定的远端（<c>clone</c> 传仓库地址，<c>fetch/pull/push</c> 传远端名或地址；可为 null）。</param>
public sealed record GitProcessRequest(string? UserId, string WorkingDirectory, string? Remote);

/// <summary>
/// 一次 git 网络命令使用的进程环境；<see cref="IDisposable.Dispose"/> 时清理临时资源。
/// </summary>
public interface IGitProcessEnvironment : IDisposable
{
    /// <summary>追加/覆盖到 git 子进程的环境变量（如 <c>GIT_CONFIG_GLOBAL</c>、<c>GIT_TERMINAL_PROMPT</c>）。</summary>
    IReadOnlyDictionary<string, string> Environment { get; }

    /// <summary>对命令输出脱敏（凭据被上游回显时不得进入会话记录）。</summary>
    /// <param name="text">原始输出。</param>
    /// <returns>脱敏后的文本。</returns>
    string SanitizeOutput(string text);
}

/// <summary>
/// 可选契约：为 git 网络命令（clone / fetch / pull / push）提供一次性进程环境。
/// </summary>
/// <remarks>
/// 返回 null 表示不干预：命令按宿主原有 git 配置（全局 <c>credential.helper</c>、代理、insteadOf 等）执行。
/// 实现方只在命中用户级凭据时返回环境，避免覆盖全局配置。
/// <para>
/// 环境生效时框架会额外追加 <c>-c credential.helper=</c> 清空凭据助手，保证本次注入的认证头不被
/// 宿主凭据助手给出的另一份凭据顶掉；实现方无需自己处理这一项。
/// </para>
/// </remarks>
public interface IGitProcessEnvironmentProvider
{
    /// <summary>按会话用户与仓库准备进程环境。</summary>
    /// <param name="request">命令上下文。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>进程环境；无需注入时为 null。</returns>
    Task<IGitProcessEnvironment?> CreateAsync(GitProcessRequest request, CancellationToken cancellationToken = default);
}