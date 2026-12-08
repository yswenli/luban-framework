/****************************************************************************
  _           ____                ______                     __          __        _
 | |         |  _ \              |  ____|                    \ \        / /       | |
 | |    _   _| |_) | __ _ _ __   | |__| |__ _ __ _ __ ___   __\ \  /\  / /__  _ __| | __
 | |   | | | |  _ < / _` | '_ \  |  __|  __/ _` | '_ ` _ \ / _ \ \/  \/ / _ \| '__| |/ /
 | |___| |_| | |_) | (_| | | | |_| |  | | | (_| | | | | | |  __/\  /\  / (_) | |  |   <
 |______\__,_|____/ \__,_|_| |_(_)_|  |_|  \__,_|_| |_| |_|\___| \/  \/ \___/|_|  |_|\_\
*Copyright @ yswenli All Rights Reserved.
*CLR版本： .net10.0
*命名空间：LuBan.AIAgent.Tools.FileSystem
*文件名： PathAdvisor
*描述：路径不存在时的候选提示
*
*****************************************************************************/

namespace LuBan.AIAgent.Tools.FileSystem;

/// <summary>
/// 路径不存在时的候选提示。
/// </summary>
/// <remarks>
/// 「未找到文件」只回一句原始错误，模型只能靠猜再试（真机：前端路径漏了一层目录，
/// 连续 2～3 轮把同一组错误路径换来换去）。这里按文件系统实况补两条可操作信息：
/// 同目录下最相似的条目，以及最近一个存在的上级目录下有哪些子目录。
/// </remarks>
internal static class PathAdvisor
{
    /// <summary>单目录最多扫描的条目数（防止在超大目录上付出可观的枚举开销）。</summary>
    private const int MaxScanEntries = 2000;

    /// <summary>最多给出的候选条数。</summary>
    private const int MaxCandidates = 3;

    /// <summary>
    /// 生成路径不存在时的补充提示；无法给出建议时返回空串。
    /// </summary>
    /// <param name="path">调用方传入的路径（相对或绝对）。</param>
    /// <returns>可直接拼在失败文案后的多行提示。</returns>
    internal static string Describe(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return string.Empty;
        }

        string full;
        try
        {
            full = Path.GetFullPath(path);
        }
        catch
        {
            return "路径本身不合法：请检查是否含非法字符或过长的片段。";
        }

        if (File.Exists(full) || Directory.Exists(full))
        {
            return string.Empty;
        }

        var parent = Path.GetDirectoryName(full);
        var fileName = Path.GetFileName(full);

        // 同一目录存在：先看同名的文件是不是只是换了一层目录（最常见：父目录对了、子目录名错）
        if (!string.IsNullOrEmpty(parent) && Directory.Exists(parent))
        {
            var located = FindInChildDirectories(Path.GetDirectoryName(parent), fileName);
            if (located.Count > 0)
            {
                return $"该文件不在 {parent}，实际位于：" + Environment.NewLine
                    + string.Join(Environment.NewLine, located.Select(x => "  " + x));
            }

            var candidates = FindSimilarEntries(parent, fileName);
            if (candidates.Count > 0)
            {
                return "同目录下最接近的条目（可能是你要找的路径）：" + Environment.NewLine
                    + string.Join(Environment.NewLine, candidates.Select(x => "  " + x))
                    + Environment.NewLine + SearchHint(fileName);
            }

            // 没有相近条目时列出该目录的子目录：传错一层目录名是最常见的错法
            var siblings = ListChildDirectories(parent);
            return (siblings.Count == 0
                ? $"同目录 {parent} 下没有相近的条目，也没有子目录。"
                : $"{parent} 下没有匹配的条目。该目录实际存在的子目录：" + Environment.NewLine
                  + string.Join(Environment.NewLine, siblings.Select(x => "  " + x)))
                + Environment.NewLine + SearchHint(fileName);
        }

        // 上一级不存在：找到最近一个存在的祖先，列出它的子目录，让调用方看出缺的是哪一层
        var ancestor = parent;
        while (!string.IsNullOrEmpty(ancestor) && !Directory.Exists(ancestor))
        {
            ancestor = Path.GetDirectoryName(ancestor);
        }

        if (string.IsNullOrEmpty(ancestor))
        {
            return "该路径的上级目录都不存在；请先确认根目录是否写错（用 LS \".\" 查看工作区根）。";
        }

        var children = ListChildDirectories(ancestor);
        var remainder = Path.GetRelativePath(ancestor, full);
        var locatedInAncestor = FindInChildDirectories(ancestor, fileName);
        if (locatedInAncestor.Count > 0)
        {
            return $"不存在的部分是 '{remainder}'。该文件实际位于：" + Environment.NewLine
                + string.Join(Environment.NewLine, locatedInAncestor.Select(x => "  " + x));
        }

        if (children.Count == 0)
        {
            return $"不存在的部分是 '{remainder}'，其上级 {ancestor} 下没有子目录。" + Environment.NewLine
                + SearchHint(fileName);
        }

        return $"不存在的部分是 '{remainder}'。{ancestor} 下实际存在的子目录：" + Environment.NewLine
            + string.Join(Environment.NewLine, children.Select(x => "  " + x))
            + Environment.NewLine + SearchHint(fileName);
    }

    /// <summary>找不到时的兜底建议：按文件名做一次全局搜索。</summary>
    private static string SearchHint(string fileName)
        => string.IsNullOrWhiteSpace(fileName)
            ? "请用 LS 逐层确认目录名。"
            : $"若仍不是目标文件，可用 Glob 按文件名搜索（pattern=**/{fileName}）。";

    /// <summary>在指定目录的直接子目录里找同名文件（最多 3 处），用于「父目录对、子目录错」的场景。</summary>
    private static List<string> FindInChildDirectories(string? directory, string fileName, int maxDirectories = 24, int maxHits = 3)
    {
        var hits = new List<string>();
        if (string.IsNullOrEmpty(directory) || string.IsNullOrWhiteSpace(fileName) || !Directory.Exists(directory))
        {
            return hits;
        }

        try
        {
            foreach (var child in Directory.EnumerateDirectories(directory).Take(maxDirectories))
            {
                var candidate = Path.Combine(child, fileName);
                if (File.Exists(candidate))
                {
                    hits.Add(candidate);
                    if (hits.Count >= maxHits)
                    {
                        break;
                    }
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 目录不可读：按没有命中处理
        }

        return hits;
    }

    /// <summary>列出目录下与目标名称最相似的条目（最多 3 个）。</summary>
    private static List<string> FindSimilarEntries(string directory, string name)
    {
        var target = name.Trim();
        if (target.Length == 0)
        {
            return [];
        }

        var targetStem = Path.GetFileNameWithoutExtension(target);
        var targetExtension = Path.GetExtension(target);
        var scored = new List<(int Score, string Path)>();

        IEnumerable<string> entries;
        try
        {
            // 必须在这里物化：EnumerateFileSystemEntries 是惰性枚举，
            // 只包住赋值会让「迭代中途才抛」的权限/IO 异常漏到上层，变成一句无关的「操作失败」。
            entries = new List<string>(Directory.EnumerateFileSystemEntries(directory).Take(MaxScanEntries));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }

        foreach (var entry in entries)
        {
            var candidate = Path.GetFileName(entry);
            var score = Score(target, targetStem, targetExtension, candidate);
            if (score > 0)
            {
                scored.Add((score, entry));
            }
        }

        return scored
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Path, StringComparer.OrdinalIgnoreCase)
            .Take(MaxCandidates)
            .Select(x => x.Path + (Directory.Exists(x.Path) ? Path.DirectorySeparatorChar.ToString() : string.Empty))
            .ToList();
    }

    /// <summary>给候选名称打分：忽略大小写相同 &gt; 同名不同扩展名 &gt; 前缀相同 &gt; 包含 &gt; 同扩展名。</summary>
    private static int Score(string target, string targetStem, string targetExtension, string candidate)
    {
        if (string.Equals(candidate, target, StringComparison.OrdinalIgnoreCase))
        {
            return 100;
        }

        var candidateStem = Path.GetFileNameWithoutExtension(candidate);
        if (string.Equals(candidateStem, targetStem, StringComparison.OrdinalIgnoreCase))
        {
            return 90;
        }

        if (candidate.StartsWith(targetStem, StringComparison.OrdinalIgnoreCase)
            || targetStem.StartsWith(candidateStem, StringComparison.OrdinalIgnoreCase))
        {
            return 70;
        }

        // 过短的名字（如 a.ts）做包含匹配会把整目录都算成候选，跳过
        if (targetStem.Length >= 3
            && (candidate.Contains(targetStem, StringComparison.OrdinalIgnoreCase)
                || targetStem.Contains(candidateStem, StringComparison.OrdinalIgnoreCase)))
        {
            return 50;
        }

        return !string.IsNullOrEmpty(targetExtension)
               && string.Equals(Path.GetExtension(candidate), targetExtension, StringComparison.OrdinalIgnoreCase)
            ? 30
            : 0;
    }

    /// <summary>列出目录下的子目录名（最多 8 个，带分隔符）。</summary>
    private static List<string> ListChildDirectories(string directory)
    {
        try
        {
            return Directory.EnumerateDirectories(directory)
                .Take(MaxScanEntries)
                .Select(x => Path.GetFileName(x) + Path.DirectorySeparatorChar)
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                .Take(8)
                .ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}