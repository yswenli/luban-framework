/****************************************************************************
*Copyright @ yswenli All Rights Reserved.
*CLR版本： .net10.0
*命名空间：LuBan.AIAgent.Hosting
*文件名： WorkspaceAgentsMd
*版本号： V1.0.0.1
*描述：工作区根目录 AGENTS.md 的内容版本读取
*
*****************************************************************************/

namespace LuBan.AIAgent.Hosting;

/// <summary>
/// 工作区根目录 AGENTS.md 的内容版本读取。
/// </summary>
internal static class WorkspaceAgentsMd
{
    private const int MaxReadAttempts = 3;

    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(50);

    /// <summary>工作区规约文件名。</summary>
    internal const string FileName = "AGENTS.md";

    /// <summary>文件不存在时的版本标记。</summary>
    internal const string MissingVersion = "missing";

    /// <summary>
    /// 读取工作区根目录 AGENTS.md 的内容版本。
    /// </summary>
    /// <param name="rootPath">工作区根目录。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>内容 SHA256；文件不存在返回 <see cref="MissingVersion"/>；持续不可读返回 null。</returns>
    /// <remarks>
    /// 文件被编辑器短暂占用时重试；取消异常原样抛出。不可读是缓存判断的独立状态，
    /// 由调用方决定沿用旧 Agent 还是拒绝本轮，不能与“文件不存在”混为一谈。
    /// </remarks>
    internal static async Task<string?> GetVersionAsync(string rootPath, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(rootPath)) return MissingVersion;

        string path;
        try
        {
            path = Path.Combine(rootPath, FileName);
            if (!File.Exists(path)) return MissingVersion;
        }
        catch (Exception ex) when (IsPathError(ex))
        {
            return null;
        }

        for (var attempt = 1; attempt <= MaxReadAttempts; attempt++)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                await using var stream = new FileStream(
                    path,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete,
                    bufferSize: 4096,
                    FileOptions.Asynchronous | FileOptions.SequentialScan);
                var hash = await SHA256.HashDataAsync(stream, ct).ConfigureAwait(false);
                return Convert.ToHexString(hash);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
            {
                return MissingVersion;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (attempt == MaxReadAttempts) return null;
                await Task.Delay(RetryDelay, ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (IsPathError(ex))
            {
                return null;
            }
        }

        return null;
    }

    /// <summary>是否为可归因到 AGENTS.md 读取的异常。</summary>
    internal static bool IsReadError(Exception ex)
        => ex is IOException
            or UnauthorizedAccessException
            or ArgumentException
            or NotSupportedException
            or System.Security.SecurityException;

    private static bool IsPathError(Exception ex)
        => ex is ArgumentException
            or NotSupportedException
            or System.Security.SecurityException;
}