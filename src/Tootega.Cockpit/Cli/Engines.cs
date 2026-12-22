using System;
using System.Collections.Generic;
using Tootega.Cockpit.Settings;

namespace Tootega.Cockpit.Cli
{
    /// <summary>
    /// Which engine backs a conversation: the official Claude Code CLI, OpenAI's Codex CLI, or
    /// the Tootega agent (a local model, no account, no cost). Port of src/cli/Engine.ts.
    ///
    /// All reach the UI through the SAME process contract — stream-json over stdin/stdout, the
    /// shapes in Protocol/Events.cs. Claude and Tootega speak it natively; Codex speaks
    /// JSON-RPC, so its tabs spawn Codex/codex-bridge.js, which drives `codex app-server` and
    /// translates (shared/codex/, the same source the VS Code extension uses).
    /// </summary>
    internal static class EngineIds
    {
        public const string Claude = "claude";
        public const string Codex = "codex";
        public const string Tootega = "tootega";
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
        public IReadOnlyList<string> Available =>
            TootegaEnabled
                ? new[] { EngineIds.Claude, EngineIds.Codex, EngineIds.Tootega }
                : new[] { EngineIds.Claude, EngineIds.Codex };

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
            engine == EngineIds.Codex ? "Codex CLI"
            : engine == EngineIds.Tootega ? "Tootega Code CLI"
            : "Claude Code CLI";

        /// <summary>Configured executable of the engine (for Codex: the CLI, not the bridge).</summary>
        public string PathFor(string engine)
        {
            var configured = engine == EngineIds.Codex ? _settings.CodexPath
                : engine == EngineIds.Tootega ? _settings.TootegaPath
                : _settings.ClaudePath;
            if (!string.IsNullOrWhiteSpace(configured)) return configured.Trim();
            return engine == EngineIds.Codex ? "codex" : engine == EngineIds.Tootega ? "agent.exe" : "claude";
        }

        /// <summary>host:port of the Tootega engine server. Empty means the agent's default.</summary>
        public string TootegaServer => (_settings.TootegaServer ?? string.Empty).Trim();
    }
}
