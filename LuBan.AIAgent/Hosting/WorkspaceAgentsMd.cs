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

    /// <summary>
    /// 注入系统提示词时的默认字符上限（20000）。
    /// </summary>
    /// <remarks>
    /// AGENTS.md 每轮都在系统提示词里，超长文件会持续占用前缀 token；
    /// 超限时只注入开头 + 标题大纲，细节让模型按需 Read，避免整份规约常驻上下文。
    /// </remarks>
    internal const int DefaultPromptMaxChars = 20000;

    /// <summary>大纲最多列出的标题条数。</summary>
    private const int MaxOutlineEntries = 40;

    /// <summary>
    /// 把 AGENTS.md 内容压缩到可直接注入系统提示词的形式。
    /// </summary>
    /// <param name="content">文件原文。</param>
    /// <param name="maxChars">字符上限，&lt;=0 表示不限。</param>
    /// <returns>注入文本；原文超限时附标题大纲与按需读取提示。</returns>
    internal static string ComposeForPrompt(string content, int maxChars)
    {
        if (string.IsNullOrEmpty(content)) return string.Empty;
        if (maxChars <= 0 || content.Length <= maxChars) return content;

        // 在行边界截断，避免半行/半个代码块破坏提示词结构
        var cut = maxChars;
        var newline = content.LastIndexOf('\n', Math.Min(maxChars, content.Length - 1));
        if (newline > maxChars / 2) cut = newline;

        var sb = new System.Text.StringBuilder(cut + 1024);
        sb.Append(content, 0, cut);
        sb.AppendLine();
        sb.AppendLine();
        sb.AppendLine($"[AGENTS.md 过长，原文 {content.Length} 字符，已注入前 {cut} 字符。"
            + $"完整内容请用 Read(path=\"{FileName}\") 按 offset/limit 分段查看；以下是文件大纲：]");

        var entries = 0;
        var lineNo = 0;
        using var reader = new StringReader(content);
        string? line;
        while (entries < MaxOutlineEntries && (line = reader.ReadLine()) != null)
        {
            lineNo++;
            var trimmed = line.TrimStart();
            if (trimmed.Length < 2 || trimmed[0] != '#') continue;
            // 只收 markdown ATX 标题：# 后必须是空格或行尾
            var level = 0;
            while (level < trimmed.Length && trimmed[level] == '#') level++;
            if (level > 6) continue;
            if (level < trimmed.Length && trimmed[level] != ' ') continue;

            var title = trimmed.TrimStart('#').Trim();
            if (title.Length == 0) continue;
            if (title.Length > 80) title = title[..80] + "…";
            sb.AppendLine($"- L{lineNo}: {title}");
            entries++;
        }

        return sb.ToString();
    }

    private static bool IsPathError(Exception ex)
        => ex is ArgumentException
            or NotSupportedException
            or System.Security.SecurityException;
}