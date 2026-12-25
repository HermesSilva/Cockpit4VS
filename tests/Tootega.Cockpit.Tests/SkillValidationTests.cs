using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Tootega.Cockpit.Host;
using Xunit;

namespace Tootega.Cockpit.Tests
{
    public sealed class SkillValidationTests : IDisposable
    {
        private readonly string _root = Directory.CreateDirectory(Path.Combine(
            Path.GetTempPath(), "Cockpit skills " + Guid.NewGuid())).FullName;
        private readonly string _home = Directory.CreateDirectory(Path.Combine(
            Path.GetTempPath(), "Cockpit home " + Guid.NewGuid())).FullName;

        public void Dispose()
        {
            // Remove the junction itself before .NET Framework's recursive cleanup.
            var link = Path.Combine(_root, @".agents\skills");
            if (Directory.Exists(link)) Directory.Delete(link, false);
            Directory.Delete(_root, true);
            Directory.Delete(_home, true);
        }

        private static string Skill(string front, string body = "Do the thing.") =>
            "---\n" + front + "\n---\n" + body + "\n";

        private static string[] Rules(string markdown, string folder = "my-skill") =>
            SkillValidation.Validate(markdown, folder).Select(issue => issue.Rule).ToArray();

        private static string Repeat(string text, int count) => string.Concat(Enumerable.Repeat(text, count));

        [Fact]
        public void AcceptsASkillInsideEveryLimit()
        {
            Assert.Empty(Rules(Skill("name: my-skill\ndescription: " + new string('a', 1024))));
        }

        [Theory]
        [InlineData("description: >-\n  one\n  two\n\n  three", "one two three")]
        [InlineData("description: |\n  one\n  two", "one two")]
        [InlineData("description: \"say \\\"hi\\\": now\"", "say \"hi\": now")]
        [InlineData("description: 'it''s  here'", "it's here")]
        [InlineData("description: one\n  two\nname: x", "one two")]
        public void MeasuresADescriptionAsTheAgentsReadIt(string front, string expected)
        {
            Assert.Equal(expected, SkillValidation.Parse(Skill(front)).Fields["description"]);
        }

        [Fact]
        public void CountsCharactersNotUtf16UnitsOrBytes()
        {
            Assert.Empty(Rules(Skill("name: my-skill\ndescription: " + new string('ç', 1024))));
            Assert.Empty(Rules(Skill("name: my-skill\ndescription: " + Repeat("😀", 1024))));

            var issue = Assert.Single(SkillValidation.Validate(Skill("name: my-skill\ndescription: " + Repeat("😀", 1025)), "my-skill"));
            Assert.Equal("description-length", issue.Rule);
            Assert.Equal(1025, issue.Value);
            Assert.Equal(1024, issue.Limit);
        }

        [Fact]
        public void ReportsEachLimitAnAgentEnforces()
        {
            Assert.Equal(new[] { "frontmatter" }, Rules("# no frontmatter\n"));
            Assert.Equal(new[] { "frontmatter" }, Rules("\n---\nname: my-skill\ndescription: late\n---\n"));
            Assert.Equal(new[] { "name-missing", "description-missing" }, Rules(Skill("license: MIT")));
            Assert.Equal(new[] { "name-length" }, Rules(Skill("name: " + new string('a', 65) + "\ndescription: ok")));
            Assert.Equal(new[] { "name-format" }, Rules(Skill("name: My_Skill\ndescription: ok")));
            Assert.Equal(new[] { "name-format" }, Rules(Skill("name: my--skill\ndescription: ok")));
            Assert.Equal(new[] { "name-folder" }, Rules(Skill("name: other\ndescription: ok")));
            Assert.Equal(new[] { "compatibility-length" },
                Rules(Skill("name: my-skill\ndescription: ok\ncompatibility: " + new string('c', 501))));
            Assert.Equal(new[] { "listing-length" },
                Rules(Skill("name: my-skill\ndescription: " + new string('d', 1000) + "\nwhen_to_use: " + new string('w', 537))));
            Assert.Equal(new[] { "body-size" }, Rules(Skill("name: my-skill\ndescription: ok", new string('x', 24_001))));
        }

        private static void Write(string root, string folder, string markdown)
        {
            var directory = Directory.CreateDirectory(Path.Combine(root, folder)).FullName;
            File.WriteAllText(Path.Combine(directory, "SKILL.md"), markdown);
        }

        [Fact]
        public void ReadsEveryAgentFolderOncePerSkillAndSkipsTheSyncedOnes()
        {
            Write(_root, @".claude\skills\long", Skill("name: long\ndescription: " + new string('a', 1100)));
            Write(_root, @".claude\skills\fine", Skill("name: fine\ndescription: ok"));
            // The link the hub offers: the same skill must not be reported twice.
            Directory.CreateDirectory(Path.Combine(_root, ".agents"));
            using (var process = Process.Start(new ProcessStartInfo(
                Path.Combine(Environment.SystemDirectory, "cmd.exe"), @"/d /c mklink /J .agents\skills .claude\skills")
            {
                WorkingDirectory = _root,
                CreateNoWindow = true,
                UseShellExecute = false,
            }))
            {
                process.WaitForExit();
                Assert.Equal(0, process.ExitCode);
            }
            Write(_home, @".copilot\skills\bare", "# nothing\n");
            Write(_home, @".claude\skills\synced", "# rewritten by the account sync\n");

            var issues = SkillValidation.Inspect(_root, _home);
            Assert.Equal(new[] { "long|description-length", "bare|frontmatter" },
                issues.Select(issue => issue.Skill + "|" + issue.Rule).ToArray());
            Assert.Equal(Path.Combine(_root, @".claude\skills\long\SKILL.md"), issues[0].File);
            Assert.Equal(1100, issues[0].Value);

            var prompt = SkillValidation.FixPrompt(issues);
            Assert.Contains(issues[0].File, prompt);
            Assert.Contains("`description` has 1,100 characters; the limit is 1,024.", prompt);

            // A fixed file is measured again, not answered from the cache.
            Write(_root, @".claude\skills\long", Skill("name: long\ndescription: short now"));
            Assert.Equal(new[] { "bare" }, SkillValidation.Inspect(_root, _home).Select(issue => issue.Skill).ToArray());
        }
    }
}
