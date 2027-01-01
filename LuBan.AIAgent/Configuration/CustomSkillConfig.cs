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
*命名空间：LuBan.AIAgent.Configuration
*文件名： CustomSkillConfig
*版本号： V1.0.0.0
*唯一标识：19a7607d-97e4-4c62-80c9-cb43d9efc639
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/7/31
*描述：自定义技能配置
*
*=================================================
*修改标记
*修改时间：2026/7/31
*修改人： yswenli
*版本号： V1.0.0.0
*描述：自定义技能配置
*
*****************************************************************************/
namespace LuBan.AIAgent.Configuration;

/// <summary>
/// 自定义 Skill 配置（提示词模板型）
/// </summary>
public class CustomSkillConfig
{
    /// <summary>
    /// Skill 唯一标识
    /// </summary>
    public string Id { get; set; } = "";

    /// <summary>
    /// Skill 名称
    /// </summary>
    public string Name { get; set; } = "";

    /// <summary>
    /// Skill 描述
    /// </summary>
    public string Description { get; set; } = "";

    /// <summary>
    /// Skill 分类
    /// </summary>
    public string Category { get; set; } = "custom";

    /// <summary>
    /// 提示词模板
    /// </summary>
    public string PromptTemplate { get; set; } = "";

    /// <summary>
    /// SKILL.md 正文（不含 frontmatter）。数据库型技能用它承载正文；
    /// 非空时优先于 <see cref="PromptTemplate"/>，配置文件型技能可留空。
    /// </summary>
    public string? Content { get; set; }

    /// <summary>
    /// 技能源目录绝对路径。数据库型技能由宿主物化到本地缓存后填入，
    /// 供 UseSkill 告知模型技能目录（scripts / references 可被读取）；null 表示无物理目录。
    /// </summary>
    public string? SourceDirectory { get; set; }

    /// <summary>
    /// 是否内置技能。数据库宿主把 <c>Source=builtin</c> 行标为 true，
    /// 使工具组（删改、@ 列表）与代码内置保持同一判定口径。
    /// </summary>
    public bool IsBuiltin { get; set; }

    /// <summary>
    /// 示例列表
    /// </summary>
    public List<string> Examples { get; set; } = new();

    /// <summary>
    /// 自动激活触发关键词列表
    /// </summary>
    public List<string> TriggerKeywords { get; set; } = new();

    /// <summary>
    /// 是否启用
    /// </summary>
    public bool Enabled { get; set; } = true;
}
