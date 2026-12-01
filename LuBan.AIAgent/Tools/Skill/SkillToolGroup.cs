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
*命名空间：LuBan.AIAgent.Tools.Skill
*文件名： SkillToolGroup
*版本号： V1.0.0.0
*唯一标识：9789632d-f785-4972-a242-30881f85de84
*当前的用户域：WALLE
*创建人：yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/10/14
*描述：Skill 消费工具实现（ListSkillsAsync / UseSkillAsync）
*
*****************************************************************************/

namespace LuBan.AIAgent.Tools.Skill;

/// <summary>
/// Skill 消费工具实现。
/// </summary>
public class SkillToolGroup
{
    private readonly SkillRegistry _registry;
    private readonly SkillToolOptions _options;
    private readonly IAgentReloadTrigger? _reloadTrigger;

    /// <summary>
    /// 创建 SkillToolGroup 实例。
    /// </summary>
    public SkillToolGroup(SkillRegistry registry, SkillToolOptions options, IAgentReloadTrigger? reloadTrigger = null)
    {
        _registry = registry;
        _options = options;
        _reloadTrigger = reloadTrigger;
    }

    /// <summary>
    /// 列出当前可用的 Skill。
    /// </summary>
    /// <param name="keyword">搜索关键词，为空时列出全部。</param>
    /// <returns>Skill 列表。</returns>
    [Description("列出当前可用的 Skill（含内置与工作区级）。可传 keyword 按 Id/名称/描述模糊过滤；返回每项的 id/name/description，用 Skill 加载指定 Skill 的完整指令模板。")]
    public ToolResult<List<SkillInfo>> ListSkillsAsync(
        [Description("可选过滤关键词；省略则返回全部 Skill")]
        string? keyword = null)
    {
        var skills = string.IsNullOrWhiteSpace(keyword)
            ? _registry.GetAll()
            : _registry.Search(keyword);

        var result = skills
            .OrderBy(s => s.Id, StringComparer.OrdinalIgnoreCase)
            .Select(s => new SkillInfo
            {
                Id = s.Id,
                Name = s.Name,
                Description = s.Description,
                Category = s.Category,
                IsBuiltin = _registry.IsBuiltin(s.Id)
            })
            .ToList();

        return ToolResult.Ok(result, $"找到 {result.Count} 个 Skill。");
    }

    /// <summary>
    /// 使用指定 Skill，返回该 Skill 的详细指令模板。
    /// </summary>
    /// <param name="id">Skill Id。</param>
    /// <returns>Skill 指令模板。</returns>
    [Description("加载指定 Skill 的完整指令模板（Markdown）与技能目录（含附属文件清单），随后按模板要求执行任务。id 取自 ListSkills 的结果；内置 Skill 同样可用。")]
    public ToolResult<SkillDetail> UseSkillAsync(
        [Description("要加载的 Skill Id，如 api-review；也接受带命名空间的写法（如 superpowers:brainstorming），按去掉前缀后的 Id 匹配")]
        string id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return ToolResult.Fail<SkillDetail>("Skill Id 不能为空。");

        var skill = _registry.Get(id);
        if (skill == null)
            return ToolResult.Fail<SkillDetail>($"未找到 Skill: {id}");

        var template = skill.PromptTemplate;
        if (string.IsNullOrEmpty(template))
            return ToolResult.Fail<SkillDetail>($"Skill '{id}' 无可用指令模板。");

        // 替换 {input} 占位符为提示语
        var usableTemplate = template.Replace("{input}", "<用户问题>");

        var skillDirectory = skill.SourceDirectory;
        var files = ListSupportingFiles(skillDirectory);

        var detail = new SkillDetail
        {
            Id = skill.Id,
            Name = skill.Name,
            Description = skill.Description,
            PromptTemplate = usableTemplate,
            SkillDirectory = skillDirectory,
            Files = files
        };

        var message = string.IsNullOrEmpty(skillDirectory)
            ? $"已加载 Skill '{skill.Name}'，请按模板指令执行。"
            : $"已加载 Skill '{skill.Name}'，请按模板指令执行。技能目录：{skillDirectory}；模板中引用的附属文件（如 ./xxx.md、scripts/xxx）均在该目录下，可直接读取。";

        return ToolResult.Ok(detail, message);
    }

    /// <summary>
    /// 最多返回的附属文件条数，避免超大技能目录撑爆工具结果。
    /// </summary>
    private const int MaxSupportingFiles = 200;

    /// <summary>
    /// 枚举技能目录下的附属文件（不含 SKILL.md），返回相对路径（统一使用 / 分隔）。
    /// </summary>
    /// <param name="directory">技能目录绝对路径，可为 null。</param>
    /// <returns>按路径排序的相对路径列表；目录不存在时返回空列表。</returns>
    private static List<string> ListSupportingFiles(string? directory)
    {
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
            return new List<string>();

        try
        {
            return Directory
                .EnumerateFiles(directory, "*", SearchOption.AllDirectories)
                .Select(file => Path.GetRelativePath(directory, file).Replace('\\', '/'))
                .Where(relative => !string.Equals(relative, "SKILL.md", StringComparison.OrdinalIgnoreCase))
                .OrderBy(relative => relative, StringComparer.OrdinalIgnoreCase)
                .Take(MaxSupportingFiles)
                .ToList();
        }
        catch
        {
            return new List<string>();
        }
    }
}

/// <summary>Skill 简要信息。</summary>
public class SkillInfo
{
    /// <summary>Skill Id。</summary>
    public string Id { get; set; } = "";
    /// <summary>Skill 名称。</summary>
    public string Name { get; set; } = "";
    /// <summary>Skill 描述。</summary>
    public string Description { get; set; } = "";
    /// <summary>分类。</summary>
    public string Category { get; set; } = "";
    /// <summary>是否为内置 Skill。</summary>
    public bool IsBuiltin { get; set; }
}

/// <summary>Skill 详细信息（含指令模板）。</summary>
public class SkillDetail
{
    /// <summary>Skill Id。</summary>
    public string Id { get; set; } = "";
    /// <summary>Skill 名称。</summary>
    public string Name { get; set; } = "";
    /// <summary>Skill 描述。</summary>
    public string Description { get; set; } = "";
    /// <summary>提示词模板（已替换占位符）。</summary>
    public string PromptTemplate { get; set; } = "";
    /// <summary>
    /// 技能目录绝对路径；硬编码 / config.json 定义的 Skill 为 null。
    /// 模板中引用的附属文件路径均相对该目录。
    /// </summary>
    public string? SkillDirectory { get; set; }
    /// <summary>
    /// 技能目录下的附属文件相对路径清单（不含 SKILL.md，最多 200 条）。
    /// 供模型按需读取模板、脚本、参考资料等。
    /// </summary>
    public List<string> Files { get; set; } = new();
}