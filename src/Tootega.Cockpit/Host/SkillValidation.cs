using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Tootega.Cockpit.Protocol;

namespace Tootega.Cockpit.Host
{
    /// <summary>
    /// Checks the SKILL.md files on disk against the strictest limit any supported agent
    /// enforces, so a skill written for one of them is valid for all four. Port of
    /// src/panel/SkillValidation.ts. Read-only: the fix is a request to the agent
    /// (<see cref="FixPrompt"/>), never an edit made from here.
    ///
    /// Where each limit comes from:
    ///  - frontmatter on the first line: Claude Code ignores it elsewhere, Codex rejects the skill.
    ///  - name, 1 to 64 characters: Codex skips the skill (MAX_NAME_LEN, codex-rs/skills).
    ///  - name in lowercase letters, digits and single hyphens, equal to its folder: the Agent
    ///    Skills standard, which Copilot and Antigravity follow. Claude Code names the skill
    ///    after the folder, so a different `name` gives it two names.
    ///  - description, 1 to 1024 characters: Codex skips the skill (MAX_DESCRIPTION_LEN).
    ///  - description + when_to_use, 1536 characters: Claude Code truncates the listing there.
    ///  - compatibility, 500 characters: the standard, and Claude Code.
    ///  - body, 24,000 bytes: Antigravity cuts a preloaded body there.
    /// </summary>
    internal static class SkillValidation
    {
        internal const int NameLimit = 64;
        internal const int DescriptionLimit = 1024;
        internal const int ListingLimit = 1536;
        internal const int CompatibilityLimit = 500;
        internal const int BodyBytesLimit = 24_000;

        // Every folder one of the agents reads skills from.
        private static readonly string[] ProjectRoots = { @".claude\skills", @".agents\skills", @".github\skills" };
        private static readonly string[] HomeRoots =
            { @".claude\skills", @".agents\skills", @".copilot\skills", @".gemini\config\skills" };

        private static readonly Regex LineBreak = new Regex(@"\r?\n", RegexOptions.Compiled);
        private static readonly Regex Whitespace = new Regex(@"\s+", RegexOptions.Compiled);
        private static readonly Regex Field =
            new Regex(@"^([A-Za-z_][\w-]*):(?:[ \t]+(.*))?$", RegexOptions.Compiled | RegexOptions.ECMAScript);
        private static readonly Regex Block = new Regex(@"^[|>][-+0-9]*$", RegexOptions.Compiled);
        private static readonly Regex Escape = new Regex(@"\\(.)", RegexOptions.Compiled);
        private static readonly Regex NameFormat = new Regex(@"^[a-z0-9]+(-[a-z0-9]+)*$", RegexOptions.Compiled);

        // The hub asks on every refresh of its list; a file is read again only when it changed.
        private static readonly Dictionary<string, KeyValuePair<string, List<SkillIssue>>> Cache =
            new Dictionary<string, KeyValuePair<string, List<SkillIssue>>>(StringComparer.OrdinalIgnoreCase);

        internal sealed class ParsedSkill
        {
            public Dictionary<string, string> Fields { get; } = new Dictionary<string, string>(StringComparer.Ordinal);
            public int BodyBytes { get; set; }
        }

        /// <summary>Characters as the agents count them: code points, not UTF-16 units.</summary>
        private static int Chars(string text) => text.Count(c => !char.IsLowSurrogate(c));

        private static string Unquote(string raw)
        {
            var text = raw.Trim();
            if (text.Length >= 2 && text[0] == '"' && text[text.Length - 1] == '"')
            {
                return Escape.Replace(text.Substring(1, text.Length - 2), match =>
                {
                    var escaped = match.Groups[1].Value;
                    return escaped == "n" || escaped == "t" || escaped == "r" ? " " : escaped;
                });
            }
            if (text.Length >= 2 && text[0] == '\'' && text[text.Length - 1] == '\'')
                return text.Substring(1, text.Length - 2).Replace("''", "'");
            return text;
        }

        /// <summary>
        /// The top-level scalars of the frontmatter, each on one line with its whitespace
        /// collapsed: that is what the agents measure (Codex calls it sanitize_single_line), and
        /// it makes a folded, a literal and a plain multi-line value the same length. Not a YAML
        /// parser: nested maps and lists are skipped, since no limit applies to them.
        /// </summary>
        internal static ParsedSkill Parse(string markdown)
        {
            if (markdown == null) return null;
            if (markdown.Length > 0 && markdown[0] == '\uFEFF') markdown = markdown.Substring(1);

            var lines = LineBreak.Split(markdown);
            if (lines[0].TrimEnd() != "---") return null;
            var end = Array.FindIndex(lines, 1, line => line.TrimEnd() == "---");
            if (end < 0) return null;

            var parsed = new ParsedSkill();
            for (var i = 1; i < end; i++)
            {
                var match = Field.Match(lines[i]);
                if (!match.Success) continue;

                var first = match.Groups[2].Value.Trim();
                var rest = new List<string>();
                while (i + 1 < end && (lines[i + 1].Trim().Length == 0 || lines[i + 1][0] == ' ' || lines[i + 1][0] == '\t'))
                    rest.Add(lines[++i].Trim());

                var value = Block.IsMatch(first)
                    ? string.Join(" ", rest)
                    : Unquote(string.Join(" ", new[] { first }.Concat(rest)));
                parsed.Fields[match.Groups[1].Value] = Whitespace.Replace(value, " ").Trim();
            }

            parsed.BodyBytes = Encoding.UTF8.GetByteCount(string.Join("\n", lines.Skip(end + 1)));
            return parsed;
        }

        /// <summary>What is wrong with one SKILL.md. <paramref name="folder"/> is the directory it lives in.</summary>
        internal static List<SkillIssue> Validate(string markdown, string folder)
        {
            var issues = new List<SkillIssue>();
            var parsed = Parse(markdown);
            if (parsed == null)
            {
                issues.Add(new SkillIssue { Rule = "frontmatter" });
                return issues;
            }

            void Over(string rule, int value, int limit)
            {
                if (value > limit) issues.Add(new SkillIssue { Rule = rule, Value = value, Limit = limit });
            }
            string Get(string key) => parsed.Fields.TryGetValue(key, out var value) ? value : string.Empty;

            var name = Get("name");
            if (name.Length == 0) issues.Add(new SkillIssue { Rule = "name-missing" });
            else if (Chars(name) > NameLimit) Over("name-length", Chars(name), NameLimit);
            else if (!NameFormat.IsMatch(name)) issues.Add(new SkillIssue { Rule = "name-format" });
            else if (name != folder) issues.Add(new SkillIssue { Rule = "name-folder" });

            var description = Get("description");
            if (description.Length == 0) issues.Add(new SkillIssue { Rule = "description-missing" });
            else Over("description-length", Chars(description), DescriptionLimit);

            var when = Get("when_to_use");
            if (when.Length > 0) Over("listing-length", Chars(description) + Chars(when), ListingLimit);
            Over("compatibility-length", Chars(Get("compatibility")), CompatibilityLimit);
            Over("body-size", parsed.BodyBytes, BodyBytesLimit);
            return issues;
        }

        /// <summary>
        /// Every problem in the skills of <paramref name="cwd"/> and of the user's home, project
        /// first. A skill reached through more than one folder is reported once.
        /// </summary>
        internal static List<SkillIssue> Inspect(string cwd, string home = null)
        {
            home = home ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var roots = new List<string>();
            if (!string.IsNullOrEmpty(cwd)) roots.AddRange(ProjectRoots.Select(root => Path.Combine(cwd, root)));
            roots.AddRange(HomeRoots.Select(root => Path.Combine(home, root)));

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var found = new List<SkillIssue>();
            foreach (var root in roots)
            {
                string[] folders;
                try
                {
                    if (!Directory.Exists(root)) continue;
                    folders = Directory.GetDirectories(root);
                    Array.Sort(folders, StringComparer.Ordinal);
                }
                catch (Exception) { continue; }

                foreach (var directory in folders)
                {
                    var folder = Path.GetFileName(directory);
                    // ~/.claude/skills/synced mirrors the claude.ai account: rewritten on every
                    // sync, not ours to fix.
                    if (string.Equals(folder, "synced", StringComparison.OrdinalIgnoreCase)) continue;

                    var file = Path.Combine(directory, "SKILL.md");
                    try
                    {
                        var info = new FileInfo(file);
                        if (!info.Exists) continue;
                        var stamp = info.LastWriteTimeUtc.Ticks + ":" + info.Length;
                        // `.agents\skills` is often a junction to `.claude\skills` (the hub offers
                        // to create it) and .NET Framework cannot resolve one. The same folder
                        // name, size and write time is the same file reached twice.
                        if (!seen.Add(folder + "|" + stamp)) continue;

                        foreach (var issue in IssuesOf(file, folder, stamp))
                        {
                            found.Add(new SkillIssue
                            {
                                Skill = folder, File = file, Rule = issue.Rule, Value = issue.Value, Limit = issue.Limit,
                            });
                        }
                    }
                    catch (Exception)
                    {
                        // Unreadable: nothing to say about it.
                    }
                }
            }
            return found;
        }

        private static List<SkillIssue> IssuesOf(string file, string folder, string stamp)
        {
            lock (Cache)
            {
                if (Cache.TryGetValue(file, out var hit) && hit.Key == stamp) return hit.Value;
            }
            var issues = Validate(File.ReadAllText(file), folder);
            lock (Cache) Cache[file] = new KeyValuePair<string, List<SkillIssue>>(stamp, issues);
            return issues;
        }

        private static string N(int? value) => (value ?? 0).ToString("N0", CultureInfo.InvariantCulture);

        /// <summary>One problem, as the agent that will fix it is told.</summary>
        private static string Describe(SkillIssue issue)
        {
            switch (issue.Rule)
            {
                case "frontmatter":
                    return "It has no YAML frontmatter: the file must open with a `---` line, then `name` and `description`, then a closing `---` line.";
                case "name-missing":
                    return "The frontmatter has no `name`. Set it to the name of the skill folder.";
                case "name-length":
                    return "`name` has " + N(issue.Value) + " characters; the limit is " + N(issue.Limit) + ".";
                case "name-format":
                    return "`name` may only have lowercase letters, digits and single hyphens, and may not start or end with a hyphen.";
                case "name-folder":
                    return "`name` must be equal to the name of the skill folder, `" + issue.Skill + "`.";
                case "description-missing":
                    return "The frontmatter has no `description`. Write one that says what the skill does and when to use it.";
                case "description-length":
                    return "`description` has " + N(issue.Value) + " characters; the limit is " + N(issue.Limit) + ".";
                case "listing-length":
                    return "`description` and `when_to_use` together have " + N(issue.Value) + " characters; the limit is " + N(issue.Limit) + ".";
                case "compatibility-length":
                    return "`compatibility` has " + N(issue.Value) + " characters; the limit is " + N(issue.Limit) + ".";
                default:
                    return "The body after the frontmatter has " + N(issue.Value) + " bytes; the limit is " + N(issue.Limit) +
                           ". Move reference material to files beside SKILL.md and link them from the body.";
            }
        }

        /// <summary>
        /// The request sent to the agent once the user allows the fix. The base repo adds the
        /// language to reply in, taken from its interface locale; this port has no locale, so
        /// the agent is left to follow the conversation.
        /// </summary>
        internal static string FixPrompt(IReadOnlyList<SkillIssue> issues)
        {
            var files = issues
                .GroupBy(issue => issue.File)
                .Select(group => group.Key + "\n" + string.Join("\n", group.Select(issue => "- " + Describe(issue))));

            return string.Join("\n\n", new[]
            {
                "These skills break a limit that Claude Code, Codex, Antigravity or GitHub Copilot enforces, so one of those agents skips them, cuts them short or knows them by another name. Fix each SKILL.md below so that it is valid for all four.",
                string.Join("\n\n", files),
                string.Join("\n", new[]
                {
                    "Rules:",
                    "- Change only what the list asks for. Leave every other field, and the rest of the body, as it is.",
                    "- A length is counted in characters, on the value as YAML reads it, with each line break counted as one space.",
                    "- When you shorten a description, keep what the skill does and the words that trigger it; move the detail that no longer fits into the body.",
                    "- If a folder name itself breaks the name rule, ask before you rename the folder.",
                    "- When you finish, read each file again, count, and report the new lengths.",
                }),
            });
        }
    }
}
