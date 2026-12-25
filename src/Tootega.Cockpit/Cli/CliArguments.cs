using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Tootega.Cockpit.Cli
{
    /// <summary>
    /// Builds the engine command line. Kept apart from process management so the argument
    /// list — the part that is easy to get subtly wrong and impossible to notice — can be
    /// asserted in tests without spawning anything.
    /// </summary>
    internal static class CliArguments
    {
        /// <summary>Short BCP47 code to language name, for the prompt instruction.</summary>
        private static readonly Dictionary<string, string> LanguageNames =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["pt"] = "Brazilian Portuguese (pt-BR)",
                ["en"] = "international English",
                ["es"] = "Spanish",
                ["fr"] = "French",
                ["de"] = "German",
                ["it"] = "Italian",
            };

        /// <summary>
        /// The rule for the language of the agent's questions.
        ///
        /// Two shapes, both taken from the base extension. When a language is named — the user
        /// set one — it is named, which is what that extension's askLanguagePrompt does. When
        /// none is, the rule is the one its document export uses: write in the language that
        /// predominates in the conversation.
        ///
        /// Following the conversation is the right default <em>here</em> and not there, because
        /// this port has no locale to fall back on. The base extension asks its own UI which
        /// language the user chose; this one has no such setting by design, and the machine
        /// cannot stand in for it — on the machine this was written for, Windows reports en-US
        /// for its interface and pt-BR for its formats, while the prompts being typed are
        /// Portuguese. The conversation is the only place the answer actually is.
        /// </summary>
        public static string AskLanguagePrompt(string code)
        {
            var rule = string.IsNullOrWhiteSpace(code)
                ? "in the SAME language the user writes their prompts in — the language that " +
                  "predominates in the conversation, whatever it is"
                : "in " + (LanguageNames.TryGetValue(code, out var known) ? known : code);

            return "When you use the AskUserQuestion tool, write every question, header text, and " +
                   "option label/description " + rule + ". This language rule applies ONLY to " +
                   "AskUserQuestion content, not to your other replies.";
        }

        /// <summary>
        /// The text to append to the system prompt: the AskUserQuestion language rule plus
        /// the user's own text, merged.
        ///
        /// They are merged rather than passed as two flags because repeating
        /// --append-system-prompt does not accumulate — the last one wins — so two flags
        /// would mean one silently erasing the other.
        ///
        /// The language rule always goes, because there is no such thing as "no rule": without
        /// it the questions come back in whatever language the model defaults to, which is the
        /// bug this replaced. An empty <see cref="CliOptions.AskLanguage"/> is not "say nothing",
        /// it is "follow the conversation" — see <see cref="AskLanguagePrompt"/>.
        ///
        /// The quiet directive comes FIRST on purpose: it is a rule about the shape of every
        /// answer, and a rule of shape read after the content loses to the content.
        /// </summary>
        public static string AppendedSystemPrompt(CliOptions options)
        {
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(options.QuietPrompt))
                parts.Add(options.QuietPrompt);
            parts.Add(AskLanguagePrompt(options.AskLanguage));
            if (!string.IsNullOrWhiteSpace(options.ExtraSystemPrompt))
                parts.Add(options.ExtraSystemPrompt);

            return string.Join("\n\n", parts);
        }

        /// <summary>
        /// Arguments for the Claude Code CLI.
        /// </summary>
        /// <param name="promptFile">
        /// Path of the file holding <see cref="AppendedSystemPrompt"/>, or null to pass it
        /// inline. A file is used whenever the user's own text is involved: measured on
        /// Windows, a multi-line inline argument containing |, $ or a backtick is mangled by
        /// cmd.exe and reaches the model empty.
        /// </param>
        /// <param name="settingsFile">Path of the temporary --settings file, or null.</param>
        public static List<string> ForClaude(CliOptions options, string promptFile, string settingsFile)
        {
            var args = new List<string>
            {
                "-p",
                "--output-format", "stream-json",
                "--input-format", "stream-json",
                "--include-partial-messages",
                // Routes permission decisions through the control protocol. With this
                // sentinel the CLI emits a can_use_tool control_request instead of denying
                // silently in headless mode. AskUserQuestion also arrives this way.
                "--permission-prompt-tool", "stdio",
                "--verbose",
            };

            if (!string.IsNullOrWhiteSpace(options.Model)) { args.Add("--model"); args.Add(options.Model); }
            if (!string.IsNullOrWhiteSpace(options.Effort)) { args.Add("--effort"); args.Add(options.Effort); }

            // Always explicit, "default" included. Since CLI 2.1.285 a -p session with no mode
            // configured starts in AUTO on third-party providers or with telemetry off, so
            // leaving the flag out let the dropdown say "default" while the CLI ran its
            // classifier. The CLI now lists the mode as "manual"; "default" is still accepted
            // and older CLIs only know it.
            if (!string.IsNullOrWhiteSpace(options.PermissionMode))
            {
                args.Add("--permission-mode");
                args.Add(options.PermissionMode);
            }

            if (options.DisallowedTools != null && options.DisallowedTools.Count > 0)
            {
                args.Add("--disallowedTools");
                args.Add(string.Join(",", options.DisallowedTools));
            }

            if (options.ForwardSubagentText) args.Add("--forward-subagent-text");

            if (!string.IsNullOrWhiteSpace(options.ResumeSessionId))
            {
                args.Add("--resume");
                args.Add(options.ResumeSessionId);
            }

            var appended = AppendedSystemPrompt(options);
            if (!string.IsNullOrEmpty(appended))
            {
                if (!string.IsNullOrEmpty(promptFile))
                {
                    args.Add("--append-system-prompt-file");
                    args.Add(promptFile);
                }
                else
                {
                    args.Add("--append-system-prompt");
                    args.Add(appended);
                }
            }

            // --settings MERGES with the user's settings rather than replacing them, and
            // accepts a path or inline JSON — but inline JSON does not survive the Windows
            // shell, so a temp file is always used.
            if (!string.IsNullOrEmpty(settingsFile))
            {
                args.Add("--settings");
                args.Add(settingsFile);
            }

            return args;
        }

        /// <summary>
        /// Arguments for the Tootega agent.
        ///
        /// The shared part is the process contract itself; everything else the Claude CLI
        /// takes is either meaningless here (no account, no model catalogue, no MCP) or
        /// already covered by the agent's defaults. The agent tolerates unknown flags, but
        /// sending flags it ignores would only make a bug report harder to read.
        /// </summary>
        public static List<string> ForTootega(CliOptions options)
        {
            var args = new List<string>
            {
                "-p",
                "--output-format", "stream-json",
                "--input-format", "stream-json",
                "--include-partial-messages",
                "--permission-prompt-tool", "stdio",
                "--verbose",
                "--cwd", options.Cwd,
            };

            if (!string.IsNullOrWhiteSpace(options.Server)) { args.Add("--server"); args.Add(options.Server); }

            // The agent exits on its own when idle — one immortal process per tab becomes a
            // dozen of them. --resume is what makes that safe: the conversation is on disk,
            // and the next message brings it back.
            if (!string.IsNullOrWhiteSpace(options.ResumeSessionId))
            {
                args.Add("--resume");
                args.Add(options.ResumeSessionId);
            }

            // The agent has no plan mode; the closest thing to "do not touch anything" is
            // restricting it to read-only tools.
            if (options.PermissionMode == "plan") args.Add("--no-tools");
            // bypassPermissions is the CLI's name for "stop asking".
            if (options.PermissionMode == "bypassPermissions") args.Add("--yes");

            return args;
        }

        /// <summary>
        /// Arguments for a bridge (`node codex-bridge.js …`, `node acp-bridge.js …`).
        ///
        /// A bridge takes the settings in the Cockpit's own terms (the permission mode as the
        /// dropdown names it) and maps them itself, so both hosts behave the same. Codex has no
        /// listing levels for a skill, only on and off: the ones between are not sent. The ACP
        /// bridge ignores what its agents have no switch for (subagents, skills).
        /// </summary>
        public static List<string> ForBridge(CliOptions options, string promptFile)
        {
            var args = new List<string> { options.BridgePath };
            args.AddRange(AgentBridge.Target(options.Engine, options.ExecutablePath));
            args.Add("--cwd");
            args.Add(options.Cwd);

            void Add(string flag, string value)
            {
                if (string.IsNullOrWhiteSpace(value)) return;
                args.Add(flag);
                args.Add(value);
            }

            Add("--mode", options.PermissionMode);
            Add("--model", options.Model);
            Add("--effort", options.Effort);
            Add("--resume", options.ResumeSessionId);
            Add("--transcript-dir", options.TranscriptDir);
            if (options.DisallowedTools == null || options.DisallowedTools.Count == 0) args.Add("--agents");
            Add("--skills-off", string.Join(",", (options.SkillOverrides ?? new Dictionary<string, string>())
                .Where(kv => kv.Value == "off").Select(kv => kv.Key)));
            Add("--instructions-file", promptFile);

            return args;
        }

        /// <summary>
        /// Environment variables the engine process gets on top of the inherited ones. Kept
        /// here, next to the arguments, for the same reason: it is part of the contract with
        /// the binary and a test is the only place a mistake in it would show.
        /// </summary>
        public static Dictionary<string, string> Environment(CliOptions options)
        {
            // None of the Claude variables below mean anything to the other agents.
            if (EngineIds.IsBridged(options.Engine)) return new Dictionary<string, string>(StringComparer.Ordinal);

            var env = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                // Thinking stays off. This is the pair of alwaysThinkingEnabled:false in the
                // settings file — a budget inherited from the Visual Studio process
                // environment would switch reasoning back on despite the setting.
                ["MAX_THINKING_TOKENS"] = "0",
            };

            // Auto mode (the CLI classifier decides allow/deny) is opt-in on
            // Bedrock/Vertex/Foundry via env (2.1.158/159). Setting it when the mode is
            // 'auto' makes behaviour uniform across providers. It does NOT bypass
            // permissions — it enables the CLI's native mode, which still routes what it
            // must through control_request.
            if (options.PermissionMode == "auto") env["CLAUDE_CODE_ENABLE_AUTO_MODE"] = "1";

            // Since CLI 2.1.268 TodoWrite/Task* are only offered up to Opus 4.7 / Sonnet 4.6,
            // so on Opus 5.5 the Tasks panel has nothing to show. Opt-in: the CLI dropped them
            // on purpose for the newer models.
            if (options.EnableTodoTools) env["CLAUDE_CODE_ENABLE_TODO_TOOLS"] = "1";

            return env;
        }

        public static List<string> For(CliOptions options, string promptFile = null, string settingsFile = null)
        {
            if (EngineIds.IsBridged(options.Engine)) return ForBridge(options, promptFile);
            return options.Engine == EngineIds.Tootega
                ? ForTootega(options)
                : ForClaude(options, promptFile, settingsFile);
        }

        /// <summary>
        /// Joins arguments into a single command line.
        ///
        /// .NET Framework has no ProcessStartInfo.ArgumentList, so the quoting that Windows
        /// would otherwise do for us has to be done here, following the CommandLineToArgvW
        /// rules. Getting this wrong shows up as a path silently truncated at the first
        /// space, which is why it is one function with tests rather than inline formatting.
        /// </summary>
        public static string ToCommandLine(IEnumerable<string> args)
        {
            return string.Join(" ", args.Select(Quote));
        }

        public static string Quote(string argument)
        {
            if (argument == null) return "\"\"";
            // Unquoted is fine only when there is nothing for the parser to misread.
            if (argument.Length > 0 && argument.IndexOfAny(new[] { ' ', '\t', '"', '\n', '\v' }) < 0)
                return argument;

            var sb = new StringBuilder(argument.Length + 8);
            sb.Append('"');
            for (var i = 0; i < argument.Length; i++)
            {
                var backslashes = 0;
                while (i < argument.Length && argument[i] == '\\')
                {
                    backslashes++;
                    i++;
                }

                if (i == argument.Length)
                {
                    // Trailing backslashes must be doubled, or they would escape the
                    // closing quote.
                    sb.Append('\\', backslashes * 2);
                    break;
                }

                if (argument[i] == '"')
                {
                    sb.Append('\\', backslashes * 2 + 1);
                    sb.Append('"');
                }
                else
                {
                    sb.Append('\\', backslashes);
                    sb.Append(argument[i]);
                }
            }
            sb.Append('"');
            return sb.ToString();
        }
    }
}
