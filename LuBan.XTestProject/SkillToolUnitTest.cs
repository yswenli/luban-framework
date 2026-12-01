/****************************************************************************
  _           ____                ______                     __          __        _
 | |         |  _ \              |  ____|                    \ \        / /       | |
 | |    _   _| |_) | __ _ _ __   | |__ _ __ __ _ _ __ ___   __\ \  /\  / /__  _ __| | __
 | |   | | | |  _ < / _` | '_ \  |  __| '__/ _` | '_ ` _ \ / _ \ \/  \/ / _ \| '__| |/ /
 | |___| |_| | |_) | (_| | | | |_| |  | | | (_| | | | | | |  __/\  /\  / (_) | |  |   <
 |______\__,_|____/ \__,_|_| |_(_)_|  |_|  \__,_|_| |_| |_|\___| \/  \/ \___/|_|  |_|\_\
*Copyright @ yswenli All Rights Reserved.
*CLR版本： .net10.0
*命名空间：LuBan.XTestProject
*文件名： SkillToolUnitTest
*描述：验证 ListSkillsAsync / UseSkillAsync 工具行为
*****************************************************************************/
using LuBan.AIAgent;
using LuBan.AIAgent.Configuration;
using LuBan.AIAgent.Skills;
using LuBan.AIAgent.Tools.Skill;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace LuBan.XTestProject;

[TestClass]
public class SkillToolUnitTest
{
    [TestMethod]
    public void ListSkillsAsync_ReturnsSorted()
    {
        var skills = new[]
        {
            new TestSkill("b-skill", "B", "B desc"),
            new TestSkill("a-skill", "A", "A desc"),
        };
        var registry = new SkillRegistry(skills);
        var group = new SkillToolGroup(registry, new SkillToolOptions());

        var result = group.ListSkillsAsync(null);

        Assert.IsTrue(result.IsSuccess);
        Assert.AreEqual(2, result.Data?.Count);
        Assert.AreEqual("a-skill", result.Data?[0].Id);
        Assert.AreEqual("b-skill", result.Data?[1].Id);
    }

    [TestMethod]
    public void UseSkillAsync_ReturnsTemplate()
    {
        var skill = new TestSkillWithTemplate("demo", "Demo", "Demo desc", "Hello {input}");
        var registry = new SkillRegistry(new[] { skill });
        var group = new SkillToolGroup(registry, new SkillToolOptions());

        var result = group.UseSkillAsync("demo");

        Assert.IsTrue(result.IsSuccess);
        Assert.IsTrue(result.Data?.PromptTemplate?.Contains("<用户问题>") == true);
    }

    [TestMethod]
    public void UseSkillAsync_NotFound_ReturnsFail()
    {
        var registry = new SkillRegistry(Array.Empty<ISkill>());
        var group = new SkillToolGroup(registry, new SkillToolOptions());

        var result = group.UseSkillAsync("not-exist");

        Assert.IsFalse(result.IsSuccess);
        Assert.IsTrue(result.Message?.Contains("未找到 Skill") == true);
    }

    [TestMethod]
    public void UseSkillAsync_FileSkill_ReturnsDirectoryAndSupportingFiles()
    {
        var root = Path.Combine(Path.GetTempPath(), "luban-skill-tool-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "references"));
            Directory.CreateDirectory(Path.Combine(root, "scripts"));
            File.WriteAllText(Path.Combine(root, "SKILL.md"), "# demo");
            File.WriteAllText(Path.Combine(root, "references", "tools.md"), "tools");
            File.WriteAllText(Path.Combine(root, "scripts", "run.sh"), "echo run");

            var config = new FileSkillConfig
            {
                Id = "demo",
                Name = "Demo",
                Description = "desc",
                PromptTemplate = "Hello",
                SourcePath = Path.Combine(root, "SKILL.md")
            };
            var group = new SkillToolGroup(new SkillRegistry(new ISkill[] { new FileSkill(config) }), new SkillToolOptions());

            var result = group.UseSkillAsync("demo");

            Assert.IsTrue(result.IsSuccess);
            Assert.AreEqual(root, result.Data?.SkillDirectory, "必须把技能目录告知模型，模板里的附属文件是相对该目录的");
            CollectionAssert.AreEquivalent(
                new[] { "references/tools.md", "scripts/run.sh" },
                result.Data?.Files?.ToArray(),
                "附属文件清单应为相对技能目录的路径，且不含 SKILL.md 本身");
            StringAssert.Contains(result.Message ?? "", root, "人类可读消息也应带上技能目录");
        }
        finally
        {
            try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch { }
        }
    }

    [TestMethod]
    public void LoadFromWorkspace_LoadsUserLevelSkills_WhenWorkspaceSkillsDirMissing()
    {
        // 该用例会在真实用户级目录 ~/.luban-agent/skills 下建一个随机命名的临时技能，并在 finally 中清理，
        // 用于覆盖「工作区没有 .luban-agent/skills 时用户级技能被整体丢失」的回归。
        var userRoot = GlobalLubanAgentPath.SkillsDir;
        var id = "unit-test-user-skill-" + Guid.NewGuid().ToString("N");
        var skillDir = Path.Combine(userRoot, id);
        var workspace = Path.Combine(Path.GetTempPath(), "luban-ws-" + Guid.NewGuid().ToString("N"));

        try
        {
            Directory.CreateDirectory(skillDir);
            File.WriteAllText(
                Path.Combine(skillDir, "SKILL.md"),
                "---\nname: 用户级测试技能\ndescription: 用户级技能在无项目级技能目录的工作区也应可用\n---\n\n技能正文");
            // 故意不创建工作区下的 .luban-agent/skills
            Directory.CreateDirectory(workspace);

            var registry = new SkillRegistry(Array.Empty<ISkill>());
            registry.LoadFromWorkspace(workspace);

            var skill = registry.Get(id);
            Assert.IsNotNull(skill, "工作区没有 .luban-agent/skills 时也必须加载用户级技能");
            Assert.AreEqual("用户级测试技能", skill!.Name);
        }
        finally
        {
            try { if (Directory.Exists(skillDir)) Directory.Delete(skillDir, true); } catch { }
            try { if (Directory.Exists(workspace)) Directory.Delete(workspace, true); } catch { }
        }
    }

    private class TestSkill : ISkill
    {
        public TestSkill(string id, string name, string desc)
        {
            Id = id; Name = name; Description = desc;
        }
        public string Id { get; }
        public string Name { get; }
        public string Description { get; }
        public string Category => "test";
        public IEnumerable<string> Examples => Array.Empty<string>();
        public IEnumerable<string> TriggerKeywords => Array.Empty<string>();
        public string? PromptTemplate => null;
        public Task<SkillResult> ExecuteAsync(SkillContext context, string input)
            => Task.FromResult(SkillResult.Ok("ok"));
    }

    private sealed class TestSkillWithTemplate : ISkill
    {
        private readonly string _template;
        public TestSkillWithTemplate(string id, string name, string desc, string template)
        {
            Id = id; Name = name; Description = desc; _template = template;
        }
        public string Id { get; }
        public string Name { get; }
        public string Description { get; }
        public string Category => "test";
        public IEnumerable<string> Examples => Array.Empty<string>();
        public IEnumerable<string> TriggerKeywords => Array.Empty<string>();
        public string? PromptTemplate => _template;
        public Task<SkillResult> ExecuteAsync(SkillContext context, string input)
            => Task.FromResult(SkillResult.Ok("ok"));
    }
}