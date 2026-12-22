using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Tootega.Cockpit.Cli;
using Tootega.Cockpit.Host;
using Tootega.Cockpit.Protocol;
using Tootega.Cockpit.Session;
using Tootega.Cockpit.Stats;
using Tootega.Cockpit.Util;
using Xunit;
using CockpitSession = Tootega.Cockpit.Session.Session;

namespace Tootega.Cockpit.Tests
{
    /// <summary>
    /// The host's side of a Codex conversation. The translation itself is the bridge's, one source
    /// for both editors, and is tested in the base repo.
    /// </summary>
    public class CodexEngineTests : IDisposable
    {
        private const string Cwd = @"D:\work";
        private readonly string _root = Path.Combine(Path.GetTempPath(), "cockpit-codex-" + Guid.NewGuid().ToString("N"));

        public CodexEngineTests() => Directory.CreateDirectory(_root);

        public void Dispose()
        {
            try { Directory.Delete(_root, true); }
            catch (IOException) { }
        }

        private static string After(List<string> args, string flag) => args[args.IndexOf(flag) + 1];

        [Fact]
        public void TheBridgeGetsTheSettingsInTheCockpitsTerms()
        {
            var args = CliArguments.For(new CliOptions
            {
                Engine = EngineIds.Codex,
                ExecutablePath = "codex",
                BridgePath = "bridge.js",
                Cwd = Cwd,
                Model = "gpt-5.5",
                Effort = "low",
                PermissionMode = "plan",
                ResumeSessionId = "t1",
                TranscriptDir = "T",
                DisallowedTools = new List<string> { "Task", "Workflow" },
                SkillOverrides = new Dictionary<string, string> { ["a"] = "off", ["b"] = "name-only" },
            }, "prompt.txt");

            Assert.Equal("bridge.js", args[0]);
            Assert.Equal("codex", After(args, "--codex"));
            Assert.Equal("gpt-5.5", After(args, "--model"));
            Assert.Equal("low", After(args, "--effort"));
            Assert.Equal("plan", After(args, "--mode"));
            Assert.Equal("t1", After(args, "--resume"));
            Assert.Equal("T", After(args, "--transcript-dir"));
            Assert.Equal("a", After(args, "--skills-off"));
            Assert.Equal("prompt.txt", After(args, "--instructions-file"));
            // Subagents are off unless the option allows them.
            Assert.DoesNotContain("--agents", args);
        }

        [Fact]
        public void NoClaudeVariableReachesCodex()
        {
            Assert.Empty(CliArguments.Environment(new CliOptions { Engine = EngineIds.Codex, PermissionMode = "auto" }));
        }

        private CockpitSession NewSession(List<TurnError> errors = null, Action onAuth = null)
        {
            return new CockpitSession(new SessionHooks
            {
                Emit = _ => { },
                OnTurnError = e => errors?.Add(e),
                OnAuthRequired = onAuth,
                Cwd = () => _root,
                ClaudePath = e => e,
                Settings = () => new SessionDefaults
                {
                    Model = "opus", Effort = "max", Permission = "default", CodexModel = "gpt-5.5", CodexEffort = "low",
                },
            }, new StatsStore(Path.Combine(_root, "stats")), new SkillBodyIndex(Path.Combine(_root, "claude")));
        }

        private static ClaudeEvent Event(string json) => Json.TryDeserialize<ClaudeEvent>(json);

        [Fact]
        public void EachAgentHasItsOwnDefaultsAndATabThatChangesStartsOver()
        {
            var session = NewSession();
            session.SetEngine(EngineIds.Claude);
            session.SetModel("claude-opus-5-5");
            session.HandleEvent(Event("{\"type\":\"system\",\"subtype\":\"init\",\"session_id\":\"s-1\"}"));
            Assert.True(session.HasConversation);

            session.SetEngine(EngineIds.Codex);

            Assert.False(session.HasConversation);
            Assert.Equal("gpt-5.5", session.Model());
            Assert.Equal("low", session.Effort());
            Assert.False(session.AllowAgents());
        }

        [Fact]
        public void TheWindowTheBridgeReportsAfterTheInitCounts()
        {
            var session = NewSession();
            session.SetEngine(EngineIds.Codex);
            session.HandleEvent(Event("{\"type\":\"system\",\"subtype\":\"context_window\",\"context_window\":258400}"));
            Assert.Equal(258400, session.Snapshot().ContextLimit);
        }

        [Fact]
        public void GptTokensAreNotPricedWithClaudesTable()
        {
            var session = NewSession();
            session.SetEngine(EngineIds.Codex);
            session.HandleEvent(Event("{\"type\":\"system\",\"subtype\":\"init\",\"session_id\":\"s\",\"model\":\"gpt-5.5\"}"));
            session.HandleEvent(Event("{\"type\":\"assistant\",\"message\":{\"id\":\"m\",\"role\":\"assistant\",\"model\":\"gpt-5.5\"," +
                                      "\"content\":[],\"usage\":{\"input_tokens\":100000,\"output_tokens\":5000}}}"));
            Assert.Equal(0, session.Snapshot().SessionCostUsd);
        }

        // --- Conversations on disk ---

        private SessionLibrary Library() => new SessionLibrary(
            new SessionStore(Path.Combine(_root, "claude")), new SessionStore(Path.Combine(_root, "codex")),
            new StateStore(Path.Combine(_root, "state.json")));

        private string Write(string agent, string id, DateTime at, params string[] lines)
        {
            var dir = Path.Combine(_root, agent, SessionStore.EncodeCwd(Cwd));
            Directory.CreateDirectory(dir);
            var file = Path.Combine(dir, id + ".jsonl");
            File.WriteAllLines(file, lines);
            File.SetLastWriteTimeUtc(file, at);
            return file;
        }

        private static string User(string uuid, string turn, string text) =>
            "{\"type\":\"user\",\"uuid\":\"" + uuid + "\"," + (turn == null ? "" : "\"codexTurnId\":\"" + turn + "\",") +
            "\"message\":{\"role\":\"user\",\"content\":[{\"type\":\"text\",\"text\":\"" + text + "\"}]}}";

        [Fact]
        public void BothAgentsShareOneListAndEachConversationKnowsItsOwn()
        {
            var now = DateTime.UtcNow;
            Write("claude", "k1", now.AddMinutes(-5), User("u", null, "claude"));
            Write("codex", "c1", now, User("u", "t1", "codex"));

            var library = Library();
            Assert.Equal(new[] { "c1", "k1" }, library.List(Cwd).Select(s => s.Id));
            Assert.Equal(new[] { "codex", null }, library.List(Cwd).Select(s => s.Engine));
            Assert.Equal("c1", library.LatestSessionId(Cwd));
            Assert.Equal(EngineIds.Codex, library.EngineOf(Cwd, "c1"));
            Assert.Equal(EngineIds.Claude, library.EngineOf(Cwd, "k1"));

            Assert.True(library.Delete(Cwd, "c1"));
            Assert.Equal("k1", library.List(Cwd).Single().Id);
        }

        [Fact]
        public void ARewindTakesTheWholeTurnAndLeavesTheMarkTheBridgeApplies()
        {
            var file = Write("codex", "c1", DateTime.UtcNow,
                User("u1", "t1", "first"), User("u2", "t2", "second"), User("u3", "t2", "steered"));

            Assert.True(Library().Rewind(Cwd, "c1", "u3"));

            var left = File.ReadAllLines(file).Where(l => l.Length > 0).ToList();
            Assert.Equal(2, left.Count);
            Assert.Contains("\"u1\"", left[0]);
            Assert.Contains("codex_rewind", left[1]);
            Assert.Contains("\"t2\"", left[1]);
        }

        [Fact]
        public void AClaudeRewindLeavesNoMark()
        {
            var file = Write("claude", "k1", DateTime.UtcNow, User("u1", null, "a"), User("u2", null, "b"));
            Assert.True(Library().Rewind(Cwd, "k1", "u2"));
            Assert.Single(File.ReadAllLines(file), l => l.Length > 0);
        }
    }
}
