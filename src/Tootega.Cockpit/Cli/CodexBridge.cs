using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using Tootega.Cockpit.Protocol;
using Tootega.Cockpit.Util;

namespace Tootega.Cockpit.Cli
{
    /// <summary>A model of the user's Codex catalogue.</summary>
    internal sealed class CodexModel
    {
        public string Id { get; set; }
        public string Label { get; set; }
        public List<string> Efforts { get; set; }
        public string DefaultEffort { get; set; }
        public bool IsDefault { get; set; }
        /// <summary>Usable window. Absent until Codex caches its catalogue (first signed-in run).</summary>
        public int? ContextTokens { get; set; }
        public int? MaxContextTokens { get; set; }
    }

    /// <summary>
    /// The bundled Codex bridge, and the one-shot questions the panels ask through it: models,
    /// account, limits, MCP servers. Port of src/cli/CodexQuery.ts. The JSON-RPC itself lives in
    /// one place for both editors, shared/codex/bridge.ts.
    /// </summary>
    internal static class CodexBridge
    {
        /// <summary>
        /// The runtime the bridge runs on. The VS Code host lends it its own; Visual Studio has
        /// none to lend, so it is the user's — which an npm install of Codex implies anyway.
        /// </summary>
        public const string Node = "node";

        /// <summary>`mcp` starts the servers and `usage` goes to the network.</summary>
        private const int TimeoutMs = 30_000;

        public static string ScriptPath => Path.Combine(
            Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? string.Empty,
            "Codex", "codex-bridge.js");

        /// <summary>Root of the Codex conversations, one folder per cwd as the CLI does its own.</summary>
        /// <remarks>
        /// Outside ~/.claude/projects on purpose: listed there, a Codex id would be offered to
        /// `claude --resume`, which does not know it. Shared with the VS Code extension.
        /// </remarks>
        public static string TranscriptsRoot => Path.Combine(ClaudeHome.CockpitDir, "codex-sessions");

        /// <summary>Never throws: null when Codex could not answer (missing, too old, timed out).</summary>
        public static async Task<T> QueryAsync<T>(string codexPath, string cwd, string what, params string[] extra)
            where T : class
        {
            var args = new List<string> { ScriptPath, "--codex", codexPath, "--cwd", cwd, "--query", what };
            args.AddRange(extra);

            var result = await CliRunner.RunAsync(Node, args.ToArray(), TimeoutMs).ConfigureAwait(false);
            if (!result.Ok)
            {
                Log.Info("codex query " + what + " failed: " + result.Message());
                return null;
            }

            return Json.TryDeserialize<T>(result.Output);
        }
    }
}
