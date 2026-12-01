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
*命名空间：LuBan.AIAgent.Infrastructure
*文件名： ShellSyntaxAdvisor
*版本号： V1.0.0.0
*唯一标识：b7e4a1c9-52df-4a83-9c16-7e8f0d2b4a75
*当前的用户域：WALLE
*创建人：yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/12/1
*描述：Shell 语法差异诊断：识别 bash 专属写法并给出当前解释器的等价改写
*
*****************************************************************************/

namespace LuBan.AIAgent.Infrastructure;

using System.Text;
using System.Text.RegularExpressions;

/// <summary>
/// 单条语法差异提示。
/// </summary>
/// <param name="Fragment">命令中命中的原始片段</param>
/// <param name="Reason">不兼容的原因（中文，含实际解释器名）</param>
/// <param name="Suggestion">当前解释器的等价写法</param>
public sealed record ShellSyntaxHint(string Fragment, string Reason, string Suggestion);

/// <summary>
/// Shell 语法诊断结果。
/// </summary>
/// <param name="Hints">已识别的不兼容写法（可能为空）</param>
/// <param name="Message">回传给模型的纠正提示；无问题时为 null</param>
public sealed record ShellSyntaxAdvice(IReadOnlyList<ShellSyntaxHint> Hints, string? Message)
{
    /// <summary>未命中任何兼容性问题的空结果。</summary>
    public static readonly ShellSyntaxAdvice Empty = new([], null);

    /// <summary>是否存在明确的语法差异提示。</summary>
    public bool HasHints => Hints.Count > 0;
}

/// <summary>
/// Shell 语法差异诊断器。
/// <para>
/// 工具对外名为 Bash，但在 Windows 上通常由 pwsh / powershell / cmd 执行，bash 专属写法会直接报错。
/// 这里在命令失败（退出码非 0 且非超时）时扫描常见 bash 写法，把「命中的片段 + 原因 + 等价写法」
/// 一并回传给模型，使其能在同一个工具调用循环内自行改写成正确解释器语法后重试。
/// </para>
/// <para>只做诊断，不改写、不重跑命令：避免对已部分执行的命令产生重复副作用。</para>
/// </summary>
public static class ShellSyntaxAdvisor
{
    private const int MaxHints = 5;
    private const int MaxFragmentLength = 80;
    private const int MaxReasonsInMessage = 3;

    private static readonly ShellKind[] Both = [ShellKind.Cmd, ShellKind.PowerShell];
    private static readonly ShellKind[] CmdOnly = [ShellKind.Cmd];
    private static readonly ShellKind[] PowerShellOnly = [ShellKind.PowerShell];

    /// <summary>
    /// 诊断规则。
    /// </summary>
    /// <param name="Pattern">匹配命令中 bash 专属写法的正则</param>
    /// <param name="Shells">该写法在哪些解释器下不兼容</param>
    /// <param name="Reason">原因模板（可含 <c>{shell}</c> 占位）</param>
    /// <param name="PwshSuggestion">PowerShell 下的等价写法</param>
    /// <param name="CmdSuggestion">cmd 下的等价写法</param>
    /// <param name="RequiredShellName">额外的解释器名限定（如 powershell 5.1 专属限制）</param>
    private sealed record Rule(
        Regex Pattern,
        ShellKind[] Shells,
        string Reason,
        Func<Match, string> PwshSuggestion,
        Func<Match, string> CmdSuggestion,
        string? RequiredShellName = null);

    private static readonly Rule[] Rules =
    [
        new(
            R(@"(?m)^\s*export\s+(?<name>[A-Za-z_][A-Za-z0-9_]*)=(?<value>[^\s;&|]*)"),
            Both,
            "bash 的 export 用于设置环境变量，{shell} 不识别该关键字",
            m => $"$env:{m.Groups["name"].Value}='{m.Groups["value"].Value}'",
            m => $"set {m.Groups["name"].Value}={m.Groups["value"].Value}"),

        new(
            R(@"(?m)^\s*source\s+(?<file>[^\s;&|]+)"),
            Both,
            "bash 的 source 用于在当前会话加载脚本，{shell} 不识别该关键字",
            m => $". {m.Groups["file"].Value}（dot-source，仅对 .ps1 有效）",
            m => $"call {m.Groups["file"].Value}"),

        new(
            R(@"/dev/null"),
            Both,
            "bash 的 /dev/null 在 {shell} 中不存在",
            _ => "$null",
            _ => "nul"),

        new(
            R(@"(?:^|[;&|(]\s*)chmod\s+[^\s;&|]+"),
            Both,
            "bash 的 chmod 设置 Unix 权限位，{shell} 无对应能力",
            _ => "Windows 无 Unix 权限位，直接执行目标程序即可",
            _ => "Windows 无 Unix 权限位，直接执行目标程序即可"),

        new(
            R(@"(?:^|[;&|(]\s*)sudo\s+"),
            Both,
            "bash 的 sudo 提权在 {shell} 中不存在",
            _ => "去掉 sudo 直接执行，需要管理员权限时以管理员身份启动宿主",
            _ => "去掉 sudo 直接执行，需要管理员权限时以管理员身份启动宿主"),

        new(
            R(@"<<-?\s*['""]?(?<tag>[A-Za-z_][A-Za-z0-9_]*)['""]?\s*\r?\n"),
            Both,
            "bash 的 heredoc 输入重定向在 {shell} 中不存在",
            _ => "改用 here-string：@\" ... \"@ 或 @' ... '@ 作为字符串参数传入",
            _ => "cmd 无等价语法，改写为临时文件重定向（< 文件）"),

        new(
            R(@"\\\r?\n"),
            Both,
            "bash 用行尾反斜杠续行，{shell} 不识别",
            _ => "PowerShell 用反引号 ` 续行",
            _ => "cmd 用 ^ 续行"),

        new(
            R(@"(?m)\bfor\s+\w+\s+in\b[^\r\n]*\bdo\b"),
            Both,
            "bash 的 for … in … do … done 循环语法在 {shell} 中不适用",
            _ => "foreach ($x in $items) { ... }",
            _ => "for %x in (集合) do (命令)"),

        new(
            R(@"(?m)^\s*(?<name>[A-Za-z_][A-Za-z0-9_]*)=(?<value>\S+)\s+(?<cmd>\S+)"),
            Both,
            "bash 的「前缀赋值临时环境变量」写法在 {shell} 中不适用",
            m => $"$env:{m.Groups["name"].Value}='{m.Groups["value"].Value}'; {m.Groups["cmd"].Value}",
            m => $"set {m.Groups["name"].Value}={m.Groups["value"].Value} & {m.Groups["cmd"].Value}"),

        new(
            R(@"(?:^|[;&|(]\s*)grep\b"),
            Both,
            "grep 在 {shell} 中不存在",
            _ => "Select-String -Pattern '关键字' -Path 文件",
            _ => "findstr /s /n '关键字' 文件"),

        new(
            R(@"(?:^|[;&|(]\s*)sed\b"),
            Both,
            "sed 在 {shell} 中不存在",
            _ => "(Get-Content 文件) -replace '原','新' | Set-Content 文件",
            _ => "cmd 无等价命令，改用 PowerShell 或临时脚本"),

        new(
            R(@"(?:^|[;&|(]\s*)awk\b"),
            Both,
            "awk 在 {shell} 中不存在",
            _ => "Import-Csv / ForEach-Object 处理列",
            _ => "cmd 无等价命令，改用 PowerShell"),

        new(
            R(@"(?:^|[;&|(]\s*)(?<cmd>head|tail)\s+-\w"),
            Both,
            "head/tail 在 {shell} 中不存在",
            m => string.Equals(m.Groups["cmd"].Value, "head", StringComparison.OrdinalIgnoreCase)
                ? "Select-Object -First N"
                : "Select-Object -Last N",
            _ => "cmd 无等价命令，改用 PowerShell"),

        new(
            R(@"(?:^|[;&|(]\s*)wc\s+-\w"),
            Both,
            "wc 在 {shell} 中不存在",
            _ => "(Get-Content 文件 | Measure-Object -Line).Lines",
            _ => "find /c /v \"\" 文件"),

        new(
            R(@"(?:^|[;&|(]\s*)xargs\b"),
            Both,
            "xargs 在 {shell} 中不存在",
            _ => "ForEach-Object { ... }",
            _ => "cmd 无等价命令，改用 for /f"),

        new(
            R(@"(?:^|[;&|(]\s*)tee\b"),
            Both,
            "tee 在 {shell} 中不存在",
            _ => "Tee-Object -FilePath 文件",
            _ => "cmd 无等价命令，改用 PowerShell"),

        new(
            R(@"(?:^|[;&|(]\s*)which\b"),
            Both,
            "which 在 {shell} 中不存在",
            _ => "Get-Command 名称",
            _ => "where 名称"),

        new(
            R(@"(?:^|[;&|(]\s*)touch\b"),
            Both,
            "touch 在 {shell} 中不存在",
            _ => "New-Item -ItemType File -Path 文件 -Force",
            _ => "type nul > 文件"),

        new(
            R(@"(?:^|[;&|(]\s*)diff\b"),
            Both,
            "diff 在 {shell} 中不存在",
            _ => "Compare-Object (Get-Content a) (Get-Content b)",
            _ => "fc a b"),

        new(
            R(@"(?:^|[;&|(]\s*)find\s+\S*\s+-name\b"),
            Both,
            "bash 的 find … -name 在 {shell} 中不适用",
            _ => "Get-ChildItem -Recurse -Filter '模式'",
            _ => "dir /s /b 模式"),

        new(
            R(@"(?:^|[;&|(]\s*)ls\s+-\w"),
            Both,
            "{shell} 不支持 ls 的 bash 参数（-la 等不是有效参数）",
            _ => "Get-ChildItem -Force",
            _ => "dir /a"),

        new(
            R(@"(?:^|[;&|(]\s*)rm\s+-[A-Za-z]*[rR]"),
            Both,
            "bash 的 rm -r/-rf 在 {shell} 中不适用",
            _ => "Remove-Item -Recurse -Force 路径",
            _ => "rmdir /s /q 目录"),

        new(
            R(@"(?:^|[;&|(]\s*)cp\s+-[A-Za-z]*[rR]"),
            Both,
            "bash 的 cp -r 在 {shell} 中不适用",
            _ => "Copy-Item -Recurse 源 目标",
            _ => "xcopy /e /i 源 目标"),

        new(
            R(@"(?:^|[;&|(]\s*)mv\b"),
            CmdOnly,
            "mv 在 {shell} 中不存在",
            _ => "Move-Item 源 目标",
            _ => "move 源 目标"),

        new(
            R(@"(?:^|[;&|(]\s*)cat\b"),
            CmdOnly,
            "cat 在 {shell} 中不存在",
            _ => "Get-Content 文件",
            _ => "type 文件"),

        new(
            R(@"(?:^|[;&|(]\s*)mkdir\s+-p\b"),
            Both,
            "bash 的 mkdir -p 在 {shell} 中不适用",
            _ => "New-Item -ItemType Directory -Force -Path 路径",
            _ => "mkdir 路径"),

        new(
            R(@"(?:^|[;&|(]\s*)kill\b"),
            Both,
            "kill 在 {shell} 中不存在",
            _ => "Stop-Process -Id 进程号",
            _ => "taskkill /PID 进程号"),

        new(
            R(@"(?:^|[;&|(]\s*)unset\b"),
            Both,
            "unset 在 {shell} 中不存在",
            _ => "Remove-Item Env:变量名",
            _ => "set 变量名="),

        new(
            R(@"(?:^|[;&|(]\s*)set\s+-[A-Za-z]*e\b"),
            Both,
            "bash 的 set -e 在 {shell} 中不适用",
            _ => "$ErrorActionPreference='Stop'",
            _ => "cmd 无等价开关，逐步检查 errorlevel"),

        new(
            R(@"\[\["),
            Both,
            "bash 的 [[ ]] 条件表达式在 {shell} 中不适用",
            _ => "if (条件) { ... }",
            _ => "cmd 用 if 语句"),

        new(
            R(@"&&"),
            PowerShellOnly,
            "Windows PowerShell 5.1 不支持 && 连接符",
            _ => "改用分号 ; 顺序执行，或升级到 pwsh 7+",
            _ => "改用分号 ; 顺序执行",
            RequiredShellName: "powershell"),

        new(
            R(@"\|\|"),
            PowerShellOnly,
            "Windows PowerShell 5.1 不支持 || 连接符",
            _ => "改用 if ($LASTEXITCODE -ne 0) { ... }，或升级到 pwsh 7+",
            _ => "改用 if errorlevel 1 ...",
            RequiredShellName: "powershell"),
    ];

    private static readonly string[] PowerShellSyntaxMarkers =
    [
        "ParserError",
        "UnexpectedToken",
        "MissingEndToken",
        "is not recognized as a name of a cmdlet",
        "is not recognized as the name of a cmdlet",
        "无法将",
        "无法识别",
        "不是内部或外部命令",
    ];

    private static readonly string[] CmdSyntaxMarkers =
    [
        "不是内部或外部命令",
        "is not recognized as an internal or external command",
        "命令语法不正确",
        "The syntax of the command is incorrect",
        "文件名、目录名或卷标语法不正确",
    ];

    /// <summary>
    /// 诊断一次 Shell 执行：仅在命令失败（退出码非 0 且未超时）且解释器不是 bash 时给出提示。
    /// </summary>
    /// <param name="environment">实际使用的 Shell 环境</param>
    /// <param name="command">执行的命令原文</param>
    /// <param name="exitCode">退出码</param>
    /// <param name="stderr">标准错误输出</param>
    /// <param name="timedOut">是否因超时结束（超时不算语法问题）</param>
    /// <returns>诊断结果；无问题时返回 <see cref="ShellSyntaxAdvice.Empty"/></returns>
    public static ShellSyntaxAdvice Analyze(
        ShellEnvironment environment,
        string command,
        int exitCode,
        string? stderr,
        bool timedOut = false)
    {
        if (timedOut
            || environment.Kind is ShellKind.Bash or ShellKind.Unknown
            || exitCode == 0
            || string.IsNullOrWhiteSpace(command))
        {
            return ShellSyntaxAdvice.Empty;
        }

        var hints = new List<ShellSyntaxHint>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var rule in Rules)
        {
            if (!rule.Shells.Contains(environment.Kind))
            {
                continue;
            }

            if (rule.RequiredShellName is { } requiredName
                && !string.Equals(environment.Name, requiredName, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            foreach (Match match in rule.Pattern.Matches(command))
            {
                var fragment = Collapse(match.Value);
                if (fragment.Length == 0)
                {
                    continue;
                }

                if (fragment.Length > MaxFragmentLength)
                {
                    fragment = fragment[..MaxFragmentLength] + "…";
                }

                var reason = rule.Reason.Replace("{shell}", environment.Name, StringComparison.Ordinal);
                if (!seen.Add(fragment + "\u0001" + reason))
                {
                    continue;
                }

                var suggestion = environment.Kind == ShellKind.PowerShell
                    ? rule.PwshSuggestion(match)
                    : rule.CmdSuggestion(match);

                hints.Add(new ShellSyntaxHint(fragment, reason, suggestion));
                if (hints.Count >= MaxHints)
                {
                    break;
                }
            }

            if (hints.Count >= MaxHints)
            {
                break;
            }
        }

        var shellName = environment.Name;
        if (hints.Count > 0)
        {
            var reasons = string.Join(
                "；",
                hints.Select(h => h.Reason).Distinct(StringComparer.Ordinal).Take(MaxReasonsInMessage));

            var message = new StringBuilder()
                .Append("命令退出码 ").Append(exitCode).Append("，且写法与 ").Append(shellName).Append(" 不兼容：")
                .Append(reasons).Append("。")
                .Append("请按 ").Append(shellName).Append(" 语法改写命令后重新执行（工具名虽为 Bash，在 ")
                .Append(environment.Platform).Append(" 上实际由 ").Append(shellName).Append(" 执行）；")
                .Append("syntaxHint 字段给出了每处片段的等价写法。")
                .ToString();

            return new ShellSyntaxAdvice(hints, message);
        }

        if (LooksLikeSyntaxError(environment.Kind, stderr))
        {
            var message = $"命令退出码 {exitCode}，错误信息显示 {shellName} 无法解析或找不到该命令。"
                + $"本机实际 shell 是 {shellName}（不是 bash），请按 {shellName} 语法改写后重试；"
                + "命令语法差异较大时，可把该步骤拆成多条简单命令分别执行。";

            return new ShellSyntaxAdvice([], message);
        }

        return ShellSyntaxAdvice.Empty;
    }

    /// <summary>把诊断结果渲染为附加到工具结果 JSON 的字段值。</summary>
    /// <param name="advice">诊断结果</param>
    /// <returns>命中的提示列表；无命中返回 null</returns>
    public static IReadOnlyList<ShellSyntaxHint>? ToResultHints(ShellSyntaxAdvice advice)
        => advice.HasHints ? advice.Hints : null;

    private static bool LooksLikeSyntaxError(ShellKind kind, string? stderr)
    {
        if (string.IsNullOrWhiteSpace(stderr))
        {
            return false;
        }

        var markers = kind == ShellKind.PowerShell ? PowerShellSyntaxMarkers : CmdSyntaxMarkers;
        return markers.Any(marker => stderr.Contains(marker, StringComparison.OrdinalIgnoreCase));
    }

    private static string Collapse(string value)
        => Regex.Replace(value.Trim(), @"\s+", " ");

    private static Regex R(string pattern)
        => new(pattern, RegexOptions.Multiline | RegexOptions.CultureInvariant | RegexOptions.Compiled);
}