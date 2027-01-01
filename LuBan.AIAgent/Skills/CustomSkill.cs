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
*命名空间：LuBan.AIAgent.Skills
*文件名： CustomSkill
*版本号： V1.0.0.0
*唯一标识：新建
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/8/7
*描述：自定义 Skill 适配器，将 CustomSkillConfig 配置包装为 Skill
*
*****************************************************************************/

namespace LuBan.AIAgent.Skills;

/// <summary>
/// 自定义 Skill 适配器，将 CustomSkillConfig 包装为 Skill（纯提示词模板）
/// </summary>
public class CustomSkill : SkillBase
{
    private readonly CustomSkillConfig _config;

    /// <summary>
    /// 创建 CustomSkill 实例
    /// </summary>
    /// <param name="config">自定义 Skill 配置</param>
    public CustomSkill(CustomSkillConfig config)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
    }

    /// <summary>
    /// Skill 唯一标识
    /// </summary>
    public override string Id => _config.Id;
    /// <summary>
    /// Skill 名称
    /// </summary>
    public override string Name => _config.Name ?? "";
    /// <summary>
    /// Skill 描述
    /// </summary>
    public override string Description => _config.Description ?? "";
    /// <summary>
    /// Skill 分类
    /// </summary>
    public override string Category => _config.Category ?? "";
    /// <summary>
    /// Skill 使用示例
    /// </summary>
    public override IEnumerable<string> Examples => _config.Examples ?? Enumerable.Empty<string>();
    /// <summary>
    /// Skill 自动激活触发关键词
    /// </summary>
    public override IEnumerable<string> TriggerKeywords => _config.TriggerKeywords ?? Enumerable.Empty<string>();
    /// <summary>
    /// Skill 的提示词模板内容。数据库型技能以 <see cref="CustomSkillConfig.Content"/>（SKILL.md 正文）为准。
    /// </summary>
    public override string PromptTemplate
        => string.IsNullOrWhiteSpace(_config.Content) ? _config.PromptTemplate ?? "" : _config.Content!;

    /// <summary>
    /// Skill 源目录绝对路径。数据库型技能物化到缓存后由宿主填入，其余为 null。
    /// </summary>
    public override string? SourceDirectory => _config.SourceDirectory;

    /// <summary>
    /// 是否内置（数据库内置技能由宿主在配置里标记）。
    /// </summary>
    public override bool IsBuiltin => _config.IsBuiltin;
}