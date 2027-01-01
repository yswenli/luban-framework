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
*文件名： SkillRegistry
*版本号： V1.0.0.0
*唯一标识：新建
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/8/7
*描述：Skill 注册表，管理所有可用的 Skill（硬编码 + 工作区 + config.json，三级优先级）
*
*****************************************************************************/
namespace LuBan.AIAgent.Skills;

/// <summary>
/// Skill 注册表，管理所有可用的 Skill（硬编码 + 工作区 + config.json，三级优先级）
/// </summary>
/// <remarks>
/// 优先级：工作区文件 > 硬编码（DI）> config.json。
/// 同名 Id 高优先级优先，低优先级被忽略；工作区文件可覆盖同名内置 Skill。
/// </remarks>
public class SkillRegistry
{
    private readonly ReaderWriterLockSlim _lock = new();
    private readonly Dictionary<string, ISkill> _hardcoded = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ISkill> _workspace = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ISkill> _config = new(StringComparer.OrdinalIgnoreCase);
    private readonly Configuration.IAppConfigReader? _configReader;
    private List<ISkill> _merged = new();

    /// <summary>
    /// 创建 SkillRegistry 实例，注册硬编码 Skill 并从 config.json 加载自定义 Skill
    /// </summary>
    /// <param name="skills">硬编码的内置 Skill 列表</param>
    /// <param name="configReader">应用配置读取器，可为 null</param>
    public SkillRegistry(IEnumerable<ISkill> skills, Configuration.IAppConfigReader? configReader = null)
    {
        _configReader = configReader;
        foreach (var skill in skills)
            _hardcoded[skill.Id] = skill;
        LoadFromConfig();
    }

    /// <summary>
    /// 从工作区目录加载 SKILL.md 文件，作为工作区级 Skill
    /// </summary>
    /// <remarks>
    /// 无论工作区下是否存在 .luban-agent/skills 目录，都会调用 <see cref="SkillLoader.LoadAll"/>：
    /// 该目录只承载"项目级"技能，用户级技能（~/.luban-agent/skills 与遗留用户级目录）必须在任何工作区可见，
    /// 否则没有项目级技能的工作区会丢失全部用户级技能。
    /// </remarks>
    /// <param name="workspaceDir">工作区根目录，其下 .luban-agent/skills 目录会被扫描</param>
    public void LoadFromWorkspace(string workspaceDir)
    {
        var temp = new Dictionary<string, ISkill>(StringComparer.OrdinalIgnoreCase);
        var skillsDir = Path.Combine(workspaceDir, ".luban-agent", "skills");

        try
        {
            // LoadAll 内部已按目录存在性分别处理遗留用户级 / 规范用户级 / 项目级
            var configs = SkillLoader.LoadAll(skillsDir);
            foreach (var config in configs)
            {
                var skill = new FileSkill(config);
                temp[skill.Id] = skill;
            }
        }
        catch (Exception ex)
        {
            Logger.Error($"加载 Skill 失败: 工作区 {workspaceDir}，用户级 {SkillLoader.GetUserSkillsRoot()}", ex);
        }

        _lock.EnterWriteLock();
        try
        {
            _workspace.Clear();
            foreach (var kvp in temp)
                _workspace[kvp.Key] = kvp.Value;
            RebuildMerged();
        }
        finally
        {
            _lock.ExitWriteLock();
        }
    }

    /// <summary>
    /// 从 config.json 加载启用的自定义 Skill 配置
    /// </summary>
    public void LoadFromConfig()
    {
        var temp = new Dictionary<string, ISkill>(StringComparer.OrdinalIgnoreCase);
        
        try
        {
            if (_configReader != null)
            {
                foreach (var cfg in _configReader.CustomSkills.Where(c => c.Enabled))
                    temp[cfg.Id] = new CustomSkill(cfg);
            }
        }
        catch (Exception ex)
        {
            Logger.Error("加载 config.json Skills 失败", ex);
        }

        _lock.EnterWriteLock();
        try
        {
            _config.Clear();
            foreach (var kvp in temp)
                _config[kvp.Key] = kvp.Value;
            RebuildMerged();
        }
        finally
        {
            _lock.ExitWriteLock();
        }
    }

    /// <summary>
    /// 重新加载 config.json 与工作区 Skill
    /// </summary>
    /// <param name="workspaceDir">工作区根目录，为 null 时仅重新加载 config.json</param>
    public void Reload(string? workspaceDir = null)
    {
        LoadFromConfig();
        if (workspaceDir != null)
            LoadFromWorkspace(workspaceDir);
    }

    /// <summary>
    /// 获取合并后的全部 Skill 列表
    /// </summary>
    /// <returns>按优先级合并后的 Skill 列表</returns>
    public IReadOnlyList<ISkill> GetAll()
    {
        _lock.EnterReadLock();
        try
        {
            return _merged.ToList();
        }
        finally
        {
            _lock.ExitReadLock();
        }
    }

    /// <summary>
    /// 根据 Skill Id 获取 Skill
    /// </summary>
    /// <param name="id">Skill 唯一标识，忽略大小写；支持 <c>命名空间:Id</c> 形式与按名称查找。</param>
    /// <returns>匹配的 Skill，未找到时返回 null</returns>
    /// <remarks>
    /// 技能文档之间常用带命名空间的引用（如 <c>superpowers:brainstorming</c>），
    /// 故先按 Id 精确匹配，再按 Name，最后去掉 <c>命名空间:</c> 前缀重试一遍。
    /// </remarks>
    public ISkill? Get(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;

        var requested = id.Trim();
        _lock.EnterReadLock();
        try
        {
            return Match(requested) ?? MatchWithoutNamespace(requested);
        }
        finally
        {
            _lock.ExitReadLock();
        }
    }

    /// <summary>按 Id、再按 Name 匹配（调用方需持有读锁）。</summary>
    private ISkill? Match(string requested)
        => _merged.FirstOrDefault(skill => skill.Id.Equals(requested, StringComparison.OrdinalIgnoreCase))
           ?? _merged.FirstOrDefault(skill => skill.Name.Equals(requested, StringComparison.OrdinalIgnoreCase));

    /// <summary>去掉最后一个 <c>:</c> 之前的前缀后再匹配；无前缀时返回 null。</summary>
    private ISkill? MatchWithoutNamespace(string requested)
    {
        var separator = requested.LastIndexOf(':');
        if (separator <= 0 || separator == requested.Length - 1) return null;

        var bare = requested[(separator + 1)..].Trim();
        return bare.Length == 0 ? null : Match(bare);
    }

    /// <summary>
    /// 判断是否存在指定 Id 的 Skill
    /// </summary>
    /// <param name="id">Skill 唯一标识，忽略大小写；与 <see cref="Get"/> 采用同一套匹配规则。</param>
    /// <returns>存在返回 true，否则 false</returns>
    public bool Contains(string id) => Get(id) is not null;

    /// <summary>
    /// 根据分类获取 Skill 列表
    /// </summary>
    /// <param name="category">Skill 分类，忽略大小写</param>
    /// <returns>指定分类下的 Skill 列表</returns>
    public IReadOnlyList<ISkill> GetByCategory(string category)
    {
        _lock.EnterReadLock();
        try
        {
            return _merged.Where(s => s.Category.Equals(category, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        finally
        {
            _lock.ExitReadLock();
        }
    }

    /// <summary>
    /// 根据关键词在 Skill 的名称和描述中搜索
    /// </summary>
    /// <param name="keyword">搜索关键词，为空时返回全部 Skill</param>
    /// <returns>名称或描述中包含关键词的 Skill 列表</returns>
    public IReadOnlyList<ISkill> Search(string keyword)
    {
        _lock.EnterReadLock();
        try
        {
            if (string.IsNullOrWhiteSpace(keyword))
                return _merged.ToList();

            return _merged
                .Where(s => s.Name.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                           s.Description.Contains(keyword, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }
        finally
        {
            _lock.ExitReadLock();
        }
    }

    /// <summary>
    /// 根据输入内容自动检测最匹配的 Skill（基于触发关键词、名称和描述打分）
    /// </summary>
    /// <param name="input">用户输入内容</param>
    /// <param name="maxResults">返回的最大结果数，默认 3</param>
    /// <returns>按匹配度排序的 Skill 列表，最多 maxResults 个</returns>
    public IReadOnlyList<ISkill> DetectSkills(string input, int maxResults = 3)
    {
        if (string.IsNullOrWhiteSpace(input) || maxResults <= 0)
            return Array.Empty<ISkill>();

        var allSkills = GetAll();
        var lowerInput = input.ToLowerInvariant();
        var matches = new List<(ISkill Skill, int Score)>();

        foreach (var skill in allSkills)
        {
            int score = 0;
            foreach (var keyword in skill.TriggerKeywords)
            {
                if (!string.IsNullOrWhiteSpace(keyword) && lowerInput.Contains(keyword.ToLowerInvariant()))
                    score += 10;
            }

            if (lowerInput.Contains(skill.Name.ToLowerInvariant()))
                score += 2;
            if (lowerInput.Contains(skill.Description.ToLowerInvariant()))
                score += 1;

            if (score > 0)
                matches.Add((skill, score));
        }

        return matches
            .OrderByDescending(m => m.Score)
            .ThenBy(m => m.Skill.Name)
            .Take(maxResults)
            .Select(m => m.Skill)
            .ToList();
    }

    /// <summary>
    /// 构建用于注入系统提示词的 Skill 清单文本。
    /// </summary>
    /// <param name="maxEntries">最多列出的 Skill 条数。</param>
    /// <returns>Markdown 格式的清单文本；无 Skill 时返回提示语。</returns>
    /// <exception cref="ArgumentOutOfRangeException">maxEntries 必须为正整数。</exception>
    public string BuildCatalogPrompt(int maxEntries)
    {
        if (maxEntries <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxEntries), "maxEntries 必须为正整数。");

        var all = GetAll();
        if (all.Count == 0)
            return "## 可用 Skill 清单\n\n当前无可用 Skill。";

        var sorted = all.OrderBy(s => s.Id, StringComparer.OrdinalIgnoreCase).Take(maxEntries).ToList();

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("## 可用 Skill 清单");
        sb.AppendLine();
        sb.AppendLine("以下是当前可用的 Skill（按 Id 排序）：");
        sb.AppendLine();

        foreach (var skill in sorted)
        {
            sb.AppendLine($"- **{skill.Id}**: {skill.Description}");
        }

        if (all.Count > maxEntries)
            sb.AppendLine($"\n... 共 {all.Count} 个 Skill，已截断。");

        sb.AppendLine();
        sb.AppendLine("使用 `Skill` 工具加载指定 Skill 的详细指令。");

        return sb.ToString();
    }

    /// <summary>
    /// 判断是否为内置 Skill：代码硬编码，或配置里标记为内置（数据库 <c>Source=builtin</c> 行）。
    /// </summary>
    /// <param name="id">Skill Id。</param>
    /// <returns>内置返回 true，否则 false。</returns>
    /// <exception cref="ArgumentNullException">id 为 null。</exception>
    public bool IsBuiltin(string id)
    {
        if (id == null) throw new ArgumentNullException(nameof(id));
        _lock.EnterReadLock();
        try
        {
            return _hardcoded.ContainsKey(id)
                   || (_config.TryGetValue(id, out var skill) && skill.IsBuiltin);
        }
        finally { _lock.ExitReadLock(); }
    }

    private void RebuildMerged()
    {
        var merged = new Dictionary<string, ISkill>(StringComparer.OrdinalIgnoreCase);
        
        // 1. 最低优先级：config.json
        foreach (var kvp in _config)
            merged[kvp.Key] = kvp.Value;
        
        // 2. 中优先级：硬编码（排除被禁用的；同名的用户文件在下一步覆盖）
        var disabledBuiltin = _configReader?.DisabledBuiltinSkills;
        foreach (var kvp in _hardcoded)
        {
            if (disabledBuiltin?.Contains(kvp.Key) == true) continue;
            merged[kvp.Key] = kvp.Value;
        }

        // 3. 最高优先级：工作区文件（可覆盖同名内置 Skill）
        foreach (var kvp in _workspace)
            merged[kvp.Key] = kvp.Value;

        _merged = merged.Values.ToList();
    }
}
