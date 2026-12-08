/****************************************************************************
  _           ____                ______                     __          __        _
 | |         |  _ \              |  ____|                    \ \        / /       | |
 | |    _   _| |_) | __ _ _ __   | |__ _ __ __ _ _ __ ___   __\ \  /\  / /__  _ __| | __
 | |   | | | |  _ < / _` | '_ \  |  __| '__/ _` | '_ ` _ \ / _ \ \/  \/ / _ \| '__| |/ /
 | |___| |_| | |_) | (_| | | | |_| |  | | | (_| | | | | | |  __/\  /\  / (_) | |  |   <
 |______\__,_|____/ \__,_|_| |_(_)_|  |_|  \__,_|_| |_| |_|\___| \/  \/ \___/|_|  |_|\_\
*Copyright @ yswenli All Rights Reserved.
*CLR版本： .net10.0
*命名空间：LuBan.AIAgent.Tools.FileSystem
*文件名： EditMatcher
*描述：Edit 的匹配策略：逐字符 → 换行符归一化 → 忽略缩进/行尾空白
*
*****************************************************************************/

namespace LuBan.AIAgent.Tools.FileSystem;

/// <summary>匹配发生在哪一层。</summary>
internal enum EditMatchKind
{
    /// <summary>逐字符命中。</summary>
    Exact,

    /// <summary>只差换行符（CRLF 与 LF 不一致）。</summary>
    LineEndingNormalized,

    /// <summary>行内容一致但缩进或行尾空白不同。</summary>
    WhitespaceInsensitive
}

/// <summary>一次 Edit 的落定结果。</summary>
/// <param name="Count">匹配到的处数。</param>
/// <param name="Index">第一处匹配在原文中的起始下标；未命中为 -1。</param>
/// <param name="Updated">替换后的全文；未替换时等于原文。</param>
/// <param name="Kind">命中的层级（未命中时为 <see cref="EditMatchKind.Exact"/>）。</param>
internal sealed record EditApplication(int Count, int Index, string Updated, EditMatchKind Kind);

/// <summary>
/// Edit 的匹配与替换策略。
/// </summary>
/// <remarks>
/// 模型给出的 <c>old_string</c> 经常与文件只差两处：换行符（模型按 LF，文件是 CRLF）或缩进层级。
/// 只做逐字符匹配会让这两种情况全部失败（真机：同一文件连续 3 次编辑失败，最后改用脚本逐行 dump 才成功），
/// 因此按「逐字符 → 换行符归一化 → 忽略缩进/行尾空白」三级降级匹配；
/// 后两级只在<b>全文唯一命中</b>时接受（replace_all 除外），避免宽松匹配改错位置。
/// </remarks>
internal static class EditMatcher
{
    /// <summary>
    /// 在原文中定位并替换 <paramref name="oldText"/>。
    /// </summary>
    /// <param name="text">文件原文。</param>
    /// <param name="oldText">待替换的原文（模型给的形态）。</param>
    /// <param name="newText">替换后的文本；换行会按目标文件的约定归一化。</param>
    /// <param name="replaceAll">是否替换全部命中。</param>
    /// <returns>命中处数、首处下标、替换后的全文与命中层级。</returns>
    internal static EditApplication Apply(string text, string oldText, string newText, bool replaceAll)
    {
        var match = Locate(text, oldText);
        if (match.Count == 0)
        {
            return new EditApplication(0, -1, text, match.Kind);
        }

        if (match.Count > 1 && !replaceAll)
        {
            return new EditApplication(match.Count, match.Index, text, match.Kind);
        }

        // 新文本也按目标文件的换行约定写入：否则 CRLF 文件里会混进裸 LF，
        // 下次编辑又因为换行不一致而匹配失败。
        var replacement = NormalizeNewlines(newText, DetectNewline(text));

        // 模型常把整段连末尾换行一起复制；匹配时去掉了末尾换行，替换时也去掉，
        // 由原文件保留该换行，避免平白多出一个空行。
        if (match.TrimmedTail)
        {
            replacement = TrimOneTrailingNewline(replacement);
        }

        if (match.Kind == EditMatchKind.WhitespaceInsensitive)
        {
            var pattern = TrimOneTrailingNewline(oldText);
            var blocks = FindWhitespaceInsensitiveBlocks(text, pattern);
            var applied = replaceAll ? blocks : blocks.Take(1);
            var builder = new System.Text.StringBuilder(text);
            foreach (var block in applied.OrderByDescending(x => x.Index))
            {
                // 按「原文该行的真实缩进」逐行对齐新文本：只整体平移会让首行缩进 0 的行错位
                var aligned = AlignIndentation(replacement, pattern, block.Text);
                builder.Remove(block.Index, block.Text.Length).Insert(block.Index, aligned);
            }

            return new EditApplication(match.Count, match.Index, builder.ToString(), match.Kind);
        }

        var updated = replaceAll
            ? text.Replace(match.Pattern, replacement, StringComparison.Ordinal)
            : text[..match.Index] + replacement + text[(match.Index + match.Pattern.Length)..];
        return new EditApplication(match.Count, match.Index, updated, match.Kind);
    }

    /// <summary>
    /// 未命中时给出可操作的定位提示：文件换行符、缩进差异与最接近的候选行。
    /// </summary>
    /// <param name="text">文件原文。</param>
    /// <param name="oldText">模型给的原文。</param>
    /// <param name="path">文件路径（仅用于文案）。</param>
    /// <returns>失败文案。</returns>
    internal static string DescribeMiss(string text, string oldText, string? path = null)
    {
        var newline = DetectNewline(text) == "\r\n" ? "CRLF" : "LF";
        var lines = SplitLines(text);
        var oldLines = SplitLines(oldText);
        var oldFirst = oldLines.FirstOrDefault(x => x.Text.Trim().Length > 0);
        var header = $"未找到匹配内容（文件: {path ?? "(未知)"}；换行符 {newline}，共 {lines.Count} 行；"
            + $"old_string 共 {oldLines.Count} 行{(oldFirst.Text is null ? "" : $"，首行缩进 {CountIndent(oldFirst.Text)} 空格")}）。";

        var candidates = FindCandidateLines(lines, oldFirst.Text?.Trim());
        if (candidates.Count == 0)
        {
            return header + "请先用 Read 读取目标区间并直接复制原文（含缩进与换行），或用 Grep 确认该片段是否存在。";
        }

        var sb = new System.Text.StringBuilder(header);
        sb.AppendLine();
        sb.AppendLine("最接近的候选（真实内容，可直接复制；注意缩进）：");
        foreach (var lineNo in candidates)
        {
            var indent = CountIndent(lines[lineNo].Text);
            sb.AppendLine($"  {lineNo + 1}: {Truncate(lines[lineNo].Text, 160)}");
            sb.AppendLine($"      ↳ 该行缩进 {indent} 空格");
            for (var i = lineNo + 1; i < Math.Min(lines.Count, lineNo + 3); i++)
            {
                sb.AppendLine($"  {i + 1}: {Truncate(lines[i].Text, 160)}");
            }
        }

        return sb.ToString().TrimEnd();
    }

    /// <summary>按三级策略定位。</summary>
    private static (int Count, int Index, string Pattern, EditMatchKind Kind, bool TrimmedTail) Locate(
        string text, string oldText)
    {
        var exact = CountOccurrences(text, oldText);
        if (exact > 0)
        {
            return (exact, text.IndexOf(oldText, StringComparison.Ordinal), oldText, EditMatchKind.Exact, false);
        }

        var newline = DetectNewline(text);
        var normalized = NormalizeNewlines(oldText, newline);
        if (!string.Equals(normalized, oldText, StringComparison.Ordinal))
        {
            var count = CountOccurrences(text, normalized);
            if (count > 0)
            {
                return (count, text.IndexOf(normalized, StringComparison.Ordinal), normalized, EditMatchKind.LineEndingNormalized, false);
            }
        }

        // 末尾换行：模型常把整段连换行一起复制，而文件里该块后面还有内容，
        // 多带一个换行就永不命中。去掉末尾换行再试，替换结果也不补回（保留原文的换行）。
        var trimmed = TrimOneTrailingNewline(oldText);
        var trimmedTail = trimmed.Length != oldText.Length;
        if (trimmedTail)
        {
            var normalizedTrimmed = NormalizeNewlines(trimmed, newline);
            var count = CountOccurrences(text, normalizedTrimmed);
            if (count > 0)
            {
                return (count, text.IndexOf(normalizedTrimmed, StringComparison.Ordinal), normalizedTrimmed, EditMatchKind.LineEndingNormalized, true);
            }
        }

        var blocks = FindWhitespaceInsensitiveBlocks(text, trimmed);
        return blocks.Count > 0
            ? (blocks.Count, blocks[0].Index, "", EditMatchKind.WhitespaceInsensitive, trimmedTail)
            : (0, -1, oldText, EditMatchKind.Exact, trimmedTail);
    }

    /// <summary>按行比较（忽略行首尾空白）找出所有匹配块。</summary>
    private static List<(int Index, string Text)> FindWhitespaceInsensitiveBlocks(string text, string oldText)
    {
        var result = new List<(int Index, string Text)>();
        var lines = SplitLines(text);
        var oldLines = SplitLines(oldText);
        if (oldLines.Count == 0 || lines.Count < oldLines.Count)
        {
            return result;
        }

        var anchors = oldLines.Select(x => x.Text.Trim()).ToList();
        // 全空白的 old_string 没有可定位信息，不参与宽松匹配
        if (anchors.All(x => x.Length == 0))
        {
            return result;
        }

        for (var start = 0; start + oldLines.Count <= lines.Count; start++)
        {
            var matched = true;
            for (var i = 0; i < anchors.Count; i++)
            {
                var trimmed = lines[start + i].Text.Trim();
                if (!string.Equals(trimmed, anchors[i], StringComparison.Ordinal))
                {
                    matched = false;
                    break;
                }
            }

            if (!matched)
            {
                continue;
            }

            var begin = lines[start].Start;
            var end = lines[start + oldLines.Count - 1].End;
            result.Add((begin, text[begin..end]));
        }

        return result;
    }

    /// <summary>在原文中找与给定内容最接近的行（最多 3 处）。</summary>
    private static List<int> FindCandidateLines(List<(int Start, int End, string Text)> lines, string? trimmed)
    {
        var results = new List<int>();
        if (string.IsNullOrEmpty(trimmed))
        {
            return results;
        }

        // 精确（忽略缩进）命中优先：可能只是缩进或换行不一致
        for (var i = 0; i < lines.Count && results.Count < 3; i++)
        {
            if (string.Equals(lines[i].Text.Trim(), trimmed, StringComparison.Ordinal))
            {
                results.Add(i);
            }
        }

        if (results.Count > 0)
        {
            return results;
        }

        // 退一步：取最长的公共前缀，前缀够长（≥6 字符）即视为候选，按前缀长度排序
        var scored = new List<(int Length, int Index)>();
        for (var i = 0; i < lines.Count; i++)
        {
            var shared = SharedPrefixLength(lines[i].Text.Trim(), trimmed, 12);
            if (shared >= 6)
            {
                scored.Add((shared, i));
            }
        }

        return scored
            .OrderByDescending(x => x.Length)
            .ThenBy(x => x.Index)
            .Take(3)
            .Select(x => x.Index)
            .ToList();
    }

    /// <summary>两段文本的公共前缀长度（上限 <paramref name="max"/>）。</summary>
    private static int SharedPrefixLength(string left, string right, int max)
    {
        var limit = Math.Min(Math.Min(left.Length, right.Length), max);
        var i = 0;
        while (i < limit && left[i] == right[i])
        {
            i++;
        }

        return i;
    }

    /// <summary>按行拆分并记录每行在原文中的起止下标（行内容不含行尾的 CR/LF）。</summary>
    private static List<(int Start, int End, string Text)> SplitLines(string text)
    {
        var lines = new List<(int Start, int End, string Text)>();
        var start = 0;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] != '\n')
            {
                continue;
            }

            var end = i > start && text[i - 1] == '\r' ? i - 1 : i;
            lines.Add((start, end, text[start..end]));
            start = i + 1;
        }

        lines.Add((start, text.Length, text[start..]));
        return lines;
    }

    /// <summary>探测文件使用的换行符；无换行时按平台默认（Windows 为 CRLF）。</summary>
    internal static string DetectNewline(string text)
    {
        if (text.Contains("\r\n", StringComparison.Ordinal))
        {
            return "\r\n";
        }

        if (text.Contains('\n'))
        {
            return "\n";
        }

        return OperatingSystem.IsWindows() ? "\r\n" : "\n";
    }

    /// <summary>把任意换行形态统一成 <paramref name="newline"/>。</summary>
    internal static string NormalizeNewlines(string text, string newline)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text;
        }

        var unified = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        return newline == "\n" ? unified : unified.Replace("\n", newline, StringComparison.Ordinal);
    }

    /// <summary>去掉末尾的一个换行序列（CRLF 或 LF）；没有换行时原样返回。</summary>
    private static string TrimOneTrailingNewline(string text)
    {
        if (text.EndsWith("\r\n", StringComparison.Ordinal))
        {
            return text[..^2];
        }

        return text.EndsWith('\n') ? text[..^1] : text;
    }

    private static int CountOccurrences(string text, string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return 0;
        }

        var count = 0;
        var index = 0;
        while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }

        return count;
    }

    private static int CountIndent(string line)
    {
        var count = 0;
        while (count < line.Length && line[count] == ' ')
        {
            count++;
        }

        return count;
    }

    /// <summary>按原文实际的逐行缩进对齐新文本；行数不一致的部分保持原样。</summary>
    private static string AlignIndentation(string newText, string oldText, string actualText)
    {
        var oldLines = SplitLines(oldText);
        var actualLines = SplitLines(actualText);
        var newLines = newText.Split('\n');
        var limit = Math.Min(newLines.Length, Math.Min(oldLines.Count, actualLines.Count));

        for (var i = 0; i < limit; i++)
        {
            // 空行与纯空白行不参与对齐
            if (newLines[i].Trim().Length == 0 || oldLines[i].Text.Trim().Length == 0)
            {
                continue;
            }

            var delta = CountIndent(actualLines[i].Text) - CountIndent(oldLines[i].Text);
            if (delta > 0)
            {
                newLines[i] = new string(' ', delta) + newLines[i];
            }
            else if (delta < 0)
            {
                var remove = Math.Min(-delta, CountIndent(newLines[i]));
                newLines[i] = newLines[i][remove..];
            }
        }

        return string.Join('\n', newLines);
    }

    private static string Truncate(string value, int maxLength)
        => value.Length <= maxLength ? value : value[..maxLength] + "…";
}