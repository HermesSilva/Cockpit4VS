using System;
using System.Collections.Generic;
using System.Linq;
using Tootega.Cockpit.Settings;

namespace Tootega.Cockpit.Cli
{
    /// <summary>
    /// Which engine backs a conversation: the official Claude Code CLI, another vendor's agent
    /// CLI (OpenAI's Codex, Google's Antigravity, GitHub Copilot), or the Tootega agent (a local
    /// model, no account, no cost). Port of src/cli/Engine.ts.
    ///
    /// All reach the UI through the SAME process contract — stream-json over stdin/stdout, the
    /// shapes in Protocol/Events.cs. Claude and Tootega speak it natively. The others do not, so
    /// their tabs spawn a bundled bridge that drives the agent's own protocol and translates:
    /// codex-bridge.js for `codex app-server` (shared/codex/), acp-bridge.js for the agents that
    /// speak the Agent Client Protocol (shared/acp/) — the same sources the VS Code extension
    /// uses. Those are the BRIDGED engines, and the host treats them alike: what differs between
    /// them is in <see cref="BridgedSpec"/>, never in a branch elsewhere.
    /// </summary>
    internal static class EngineIds
    {
        public const string Claude = "claude";
        public const string Codex = "codex";
        public const string Antigravity = "antigravity";
        public const string Copilot = "copilot";
        public const string Tootega = "tootega";

        /// <summary>The agents that do not speak stream-json: a bundled bridge translates them.</summary>
        public static readonly IReadOnlyList<string> Bridged = new[] { Codex, Antigravity, Copilot };

        public static bool IsBridged(string engine) => engine != null && Bridged.Contains(engine);
    }

    /// <summary>What the host needs to know about a bridged agent's CLI.</summary>
    internal sealed class BridgedSpec
    {
        /// <summary>The agent in a sentence ("Codex conversations").</summary>
        public string Name { get; private set; }
        /// <summary>Its CLI, as the Hub names it.</summary>
        public string Label { get; private set; }
        /// <summary>Executable when the option is empty.</summary>
        public string Exe { get; private set; }
        /// <summary>The bundled bridge that is spawned, in the Codex folder beside the assembly.</summary>
        public string Bridge { get; private set; }
        /// <summary>npm package whose latest version is the CLI's, when it is published there.</summary>
        public string Package { get; private set; }
        /// <summary>Typed in a terminal to install the CLI, and to update it.</summary>
        public string Install { get; private set; }
        public string Update { get; private set; }
        /// <summary>Arguments that sign in and out. Empty = the CLI has no such command.</summary>
        public string Login { get; private set; }
        public string Logout { get; private set; }

        private const string AgyInstall =
            "powershell -NoProfile -Command \"irm https://antigravity.google/cli/install.ps1 | iex\"";

        private static readonly Dictionary<string, BridgedSpec> Specs = new Dictionary<string, BridgedSpec>(StringComparer.Ordinal)
        {
            [EngineIds.Codex] = new BridgedSpec
            {
                Name = "Codex", Label = "Codex CLI", Exe = "codex", Bridge = "codex-bridge.js",
                Package = "@openai/codex",
                Install = "npm install -g @openai/codex@latest", Update = "npm install -g @openai/codex@latest",
                Login = "login", Logout = "logout",
            },
            [EngineIds.Antigravity] = new BridgedSpec
            {
                Name = "Antigravity", Label = "Antigravity CLI", Exe = "agy", Bridge = "acp-bridge.js",
                Install = AgyInstall, Update = "agy update",
                Login = "login", Logout = "logout",
            },
            [EngineIds.Copilot] = new BridgedSpec
            {
                Name = "Copilot", Label = "GitHub Copilot CLI", Exe = "copilot", Bridge = "acp-bridge.js",
                Package = "@github/copilot",
                Install = "npm install -g @github/copilot@latest", Update = "npm install -g @github/copilot@latest",
                // The CLI signs out from inside a session (/logout), not from a subcommand.
                Login = "login", Logout = string.Empty,
            },
        };

        /// <summary>Null when the engine is not a bridged one.</summary>
        public static BridgedSpec For(string engine) =>
            engine != null && Specs.TryGetValue(engine, out var spec) ? spec : null;
    }

    internal sealed class Engines
    {
        private const string LastEngineKey = "lastEngine";

        private readonly ICockpitSettings _settings;
        private readonly Util.StateStore _state;

        public Engines(ICockpitSettings settings, Util.StateStore state)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _state = state ?? throw new ArgumentNullException(nameof(state));
        }

        /// <summary>
        /// Master switch for the local engine, off by default. Off means Tootega does not
        /// exist for this installation: nothing spawns agent.exe and the picker does not
        /// offer it. Single place to answer "is the local engine in play?".
        /// </summary>
        public bool TootegaEnabled => _settings.TootegaEnabled;

        /// <summary>Engines this installation offers.</summary>
        public IReadOnlyList<string> Available
        {
            get
            {
                var offered = new List<string> { EngineIds.Claude };
                offered.AddRange(EngineIds.Bridged);
                if (TootegaEnabled) offered.Add(EngineIds.Tootega);
                return offered;
            }
        }

        /// <summary>Narrows a stored value or a webview message to an engine on offer. Else Claude.</summary>
        public string Narrow(string engine)
        {
            foreach (var offered in Available)
                if (offered == engine) return offered;
            return EngineIds.Claude;
        }

        /// <summary>
        /// The engine a new conversation starts on: the last one picked in the panel.
        ///
        /// The panel's Agent picker is the only place the engine is chosen, per conversation. An
        /// option next to it would be a second place to choose, and the two would disagree.
        /// </summary>
        public string Default => Narrow(_state.GetString(LastEngineKey));

        public void Remember(string engine) => _state.Set(LastEngineKey, engine);

        public static string LabelFor(string engine) =>
            BridgedSpec.For(engine)?.Label
            ?? (engine == EngineIds.Tootega ? "Tootega Code CLI" : "Claude Code CLI");

        /// <summary>The agent in a sentence.</summary>
        public static string NameFor(string engine) =>
            BridgedSpec.For(engine)?.Name ?? (engine == EngineIds.Tootega ? "Tootega" : "Claude");

        /// <summary>Configured executable of the engine (for a bridged one: its CLI, not the bridge).</summary>
        public string PathFor(string engine)
        {
            var configured = engine == EngineIds.Codex ? _settings.CodexPath
                : engine == EngineIds.Antigravity ? _settings.AntigravityPath
                : engine == EngineIds.Copilot ? _settings.CopilotPath
                : engine == EngineIds.Tootega ? _settings.TootegaPath
                : _settings.ClaudePath;
            if (!string.IsNullOrWhiteSpace(configured)) return configured.Trim();
            return BridgedSpec.For(engine)?.Exe ?? (engine == EngineIds.Tootega ? "agent.exe" : "claude");
        }

        /// <summary>The default model and effort an option names for a bridged agent's conversations.</summary>
        public string ModelFor(string engine) =>
            engine == EngineIds.Codex ? _settings.CodexModel
            : engine == EngineIds.Antigravity ? _settings.AntigravityModel
            : engine == EngineIds.Copilot ? _settings.CopilotModel
            : null;

        public string EffortFor(string engine) =>
            engine == EngineIds.Codex ? _settings.CodexEffort
            : engine == EngineIds.Antigravity ? _settings.AntigravityEffort
            : engine == EngineIds.Copilot ? _settings.CopilotEffort
            : null;

        /// <summary>host:port of the Tootega engine server. Empty means the agent's default.</summary>
        public string TootegaServer => (_settings.TootegaServer ?? string.Empty).Trim();
    }
}
