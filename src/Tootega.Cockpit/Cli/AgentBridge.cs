using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using Tootega.Cockpit.Protocol;
using Tootega.Cockpit.Util;

namespace Tootega.Cockpit.Cli
{
    /// <summary>A model of the user's catalogue in a bridged agent.</summary>
    internal sealed class BridgeModel
    {
        public string Id { get; set; }
        public string Label { get; set; }
        public List<string> Efforts { get; set; }
        public string DefaultEffort { get; set; }
        public bool IsDefault { get; set; }
        /// <summary>Usable window. Absent when the agent does not publish it.</summary>
        public int? ContextTokens { get; set; }
        public int? MaxContextTokens { get; set; }
    }

    /// <summary>
    /// The bundled bridges, and the one-shot questions the panels ask through them: models,
    /// account, limits, MCP servers. Port of src/cli/BridgeQuery.ts. Each agent's protocol lives
    /// in one place for both editors: shared/codex/bridge.ts and shared/acp/bridge.ts, which
    /// answer in the same shapes.
    /// </summary>
    internal static class AgentBridge
    {
        /// <summary>
        /// The runtime the bridges run on. The VS Code host lends it its own; Visual Studio has
        /// none to lend, so it is the user's — which an npm install of Codex or Copilot implies
        /// anyway.
        /// </summary>
        public const string Node = "node";

        /// <summary>`mcp` starts the servers and `usage` goes to the network.</summary>
        private const int TimeoutMs = 30_000;

        /// <summary>The bridge script of a bridged engine, in the folder the VSIX ships them in.</summary>
        public static string ScriptPath(string engine) => Path.Combine(
            Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? string.Empty,
            "Codex", BridgedSpec.For(engine)?.Bridge ?? "codex-bridge.js");

        /// <summary>Root of an agent's conversations, one folder per cwd as the CLI does its own.</summary>
        /// <remarks>
        /// Outside ~/.claude/projects on purpose: listed there, another agent's id would be
        /// offered to `claude --resume`, which does not know it. Shared with the VS Code extension.
        /// </remarks>
        public static string TranscriptsRoot(string engine) =>
            Path.Combine(ClaudeHome.CockpitDir, engine + "-sessions");

        /// <summary>The arguments that tell a bridge which CLI to drive (the two name it differently).</summary>
        public static IEnumerable<string> Target(string engine, string cliPath) =>
            engine == EngineIds.Codex
                ? new[] { "--codex", cliPath }
                : new[] { "--agent", engine, "--cli", cliPath };

        /// <summary>Never throws: null when the agent could not answer (missing, too old, timed out).</summary>
        public static async Task<T> QueryAsync<T>(string engine, string cliPath, string cwd, string what, params string[] extra)
            where T : class
        {
            var args = new List<string> { ScriptPath(engine) };
            args.AddRange(Target(engine, cliPath));
            args.AddRange(new[] { "--cwd", cwd, "--query", what });
            args.AddRange(extra);

            var result = await CliRunner.RunAsync(Node, args.ToArray(), TimeoutMs).ConfigureAwait(false);
            if (!result.Ok)
            {
                Log.Info(engine + " query " + what + " failed: " + result.Message());
                return null;
            }

            return Json.TryDeserialize<T>(result.Output);
        }
    }
}
