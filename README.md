# Tootega Cockpit for Claude Code — Visual Studio

> **Unofficial.** Not affiliated with, endorsed by, or sponsored by Anthropic, OpenAI, Google or
> GitHub. "Claude" and "Claude Code" are trademarks of Anthropic, PBC; "Codex" of OpenAI;
> "Antigravity" and "Gemini" of Google LLC; "GitHub Copilot" of GitHub, Inc. — all used here only
> to describe interoperability. This extension talks to each vendor's official CLI; it does not
> bundle or redistribute any of them, and it never touches their credentials.

**Four coding agents, one cockpit — inside Visual Studio.**
**Claude Code · OpenAI Codex · Google Antigravity · GitHub Copilot**, side by side.

## Four agents, one cockpit

Stop switching windows, terminals and habits every time you switch models. Pick the agent **per
conversation**, in the **Agent** picker, and run them **side by side** on the same solution — the
same timeline, the same approvals, the same meters, whoever is answering.

| Agent | Runs on | You sign in with | What you get |
|---|---|---|---|
| **Claude Code** | Anthropic's `claude` CLI | your Claude account or API key | the full experience, including cache keep-alive, Remote Control and the context guard |
| **Codex** | OpenAI's `codex` CLI | your ChatGPT account or API key | GPT models, your ChatGPT plan and its 5-hour and weekly limits |
| **Antigravity** | Google's `agy` CLI | your Google account | Gemini models with thinking levels, your Google AI plan and its 5-hour and weekly limits |
| **GitHub Copilot** | GitHub's `copilot` CLI | your GitHub account | the models of your Copilot plan, each with the multiplier it costs |

**The same cockpit for all four:**

- **One timeline** — streaming answers, thinking, and a card per tool call, whatever the agent.
- **One way to stay in control** — approve, deny or always allow; **plan mode** with a plan you
  review before anything runs; the agent's questions as real controls.
- **One set of meters** — context window, tokens per turn, and each account's own plan and limits
  where the agent publishes them.
- **One list of conversations** — every saved context in the Hub, each card tagged with the agent
  that wrote it. Open one and the window goes to that agent.
- **Compare for real** — the same prompt, on the same code, in two windows, with two different
  agents. The Cockpit tells you what each one read, ran and spent.
- **Your accounts stay yours** — each agent signs in through its own official CLI. The Cockpit
  drives the CLI; it never sees a password or a token.

No lock-in, no proxy, no extra subscription: the Cockpit uses the plans you already pay for.

Each agent is exactly as capable as its own CLI. What one of them does not offer — such as Remote
Control outside Claude Code — is hidden for that conversation instead of faked.

### Setting up an agent

| Agent | Install | Sign in |
|---|---|---|
| Claude Code | [Anthropic's installer](https://www.anthropic.com/claude-code) | `claude`, then `/login` |
| Codex | `npm install -g @openai/codex` (0.179.0 or later) | `codex login` |
| Antigravity | Google's installer (1.6.4 or later) | `agy login` |
| GitHub Copilot | `npm install -g @github/copilot` (1.0.129 or later) | `copilot login` |

You only need the CLI of the agents you use. Codex, Antigravity and Copilot conversations also
need **Node.js** on the `PATH`. The Hub tells you what is missing and offers to install it and
to sign in.

Account & Usage shows the plan and the limits of the conversation's own account. Hover over a
model's context size to compare the default and maximum usable windows when available. The bar
tracks the active window, while cache reads accumulate across calls. Follow Claude Code
background commands in the *Cockpit: Background* pane of the Output window.

For Copilot, Account & Usage shows available plan quotas and request counts over the billing
period. The Hub also checks project and user skills against supported agents' limits and can,
with your permission, open a new conversation with the active agent to fix problems.

The interface is a **presentation and control layer over the selected CLI**. All
orchestration — the agent loop, tools, subagents, todos, context, cache, compaction,
permissions, MCP, hooks and skills — **lives in the CLI**. The extension renders the event
stream the CLI emits and implements the client side of its interactive protocols. It never
reimplements orchestration.

![A real turn in the Cockpit: thinking, Grep and Read cards, a task checklist, a permission diff, the test run and the answer](https://raw.githubusercontent.com/HermesSilva/Cockpit/master/images/Hero.gif)

*A real turn, recorded from the Cockpit's own interface: the agent finds a bug, plans the fix, asks before editing, runs the tests and reports.*

| | |
|---|---|
| **Author** | Tootega Pesquisa e Inovação |
| **License** | MIT |
| **Type** | Visual Studio extension (VSIX, `AsyncPackage`, WebView2 + React) |
| **Runs on** | Visual Studio 2022 (17.x) and Visual Studio 2026 (18.x), amd64 |
| **Host framework** | .NET Framework 4.7.2 |
| **Agents** | Claude Code · OpenAI Codex · Google Antigravity · GitHub Copilot — one per conversation, side by side |
| **Channel to the engine** | `claude` in headless/streaming mode (`stream-json`); the other agents through a bundled bridge to their own protocol |
| **Engine tested against** | Claude Code CLI 2.1.x |
| **Language** | International English (no localisation layer, by design) |

This is a conversion of the [VS Code extension](https://marketplace.visualstudio.com/items?itemName=HermesSilva.tootega-cockpit)
of the same name. The React webview is *the same bundle*; what changed is the host around
it. See [`docs/architecture.md`](docs/architecture.md) for how that works.

### Screenshots

| | |
|---|---|
| ![Permission with diff](https://raw.githubusercontent.com/HermesSilva/Cockpit/master/images/Permission.png)<br>**Approve with the diff in view** | ![Account and usage](https://raw.githubusercontent.com/HermesSilva/Cockpit/master/images/Session%20Statistics%20View.png)<br>**Real limits and per-model cost** |
| ![Expanded Read card](https://raw.githubusercontent.com/HermesSilva/Cockpit/master/images/Expanded%20Element%20View.png)<br>**Code that reads like code** | ![Exported HTML timeline](https://raw.githubusercontent.com/HermesSilva/Cockpit/master/images/Exported%20Timeline.gif)<br>**A transcript that still works in a browser** |

The screenshots are shared with the VS Code extension — they show only the Cockpit panel,
which is the same bundle in both IDEs.

---

## Requirements

- **Visual Studio 2022 17.0 or later**, 64-bit. Community, Professional or Enterprise.
- **The CLI of each agent you use** (see [Setting up an agent](#setting-up-an-agent)) — and
  **Node.js** on the `PATH` for Codex, Antigravity and Copilot conversations.
- **Claude Code CLI** on the `PATH`, or its full path set in the options.
  Install it from Anthropic and sign in once (`claude` → `/login`), or use the
  **Sign in to Claude (CLI)** command. Any login the CLI accepts also drives the
  Cockpit's own reads (model list, usage, voice) — a subscription `/login`, an
  `ANTHROPIC_API_KEY`, or a long-lived `claude setup-token` exported as
  `CLAUDE_CODE_OAUTH_TOKEN` (`CLAUDE_CONFIG_DIR` is honored too).
- **WebView2 runtime** — already present on any machine with Visual Studio.
- **ffmpeg**, only if you want voice dictation.

The extension spawns nothing until you open a conversation. Installing it costs you a
package load and nothing else.

## Install

From the Marketplace: **Extensions > Manage Extensions**, search for *Tootega Cockpit*.

From a `.vsix`, with Visual Studio closed:

```powershell
VSIXInstaller.exe Tootega.Cockpit.vsix
```

`scripts/reinstall.ps1` does uninstall-then-install in one step, which is what you want
while iterating — Visual Studio only redoes its menu merge on a full reinstall.

## Where it lives

| Surface | How to reach it |
|---|---|
| **Cockpit** (a conversation) | Title bar button · `Extensions > Tootega Cockpit > Open Cockpit` · `Ctrl+Alt+C` |
| **Cockpit Hub** (contexts, account, consumption) | Title bar button · `Extensions > Tootega Cockpit > Open Cockpit Hub` |
| Both windows | `View > Other Windows`, and the Solution Explorer context menu on the solution and project nodes |
| Settings | `Tools > Options > Tootega Cockpit` |
| Log | `View > Output`, pane **Tootega Cockpit** |

One window per conversation: each Cockpit window has its own folder scope and its own CLI
process, so two conversations never share state.

## What it does

**Conversation.** Token-by-token streaming, thinking as a collapsible card, a tool-call
timeline with a card per tool, markdown with syntax highlighting and a line-number gutter, find in
conversation, export to a self-contained HTML file (also auto-saved to `.cockpit\TimeLine\`
at the end of every turn), a scroll-marker rail with one mark per
prompt, and a verbosity filter that changes what you see without changing what the agent
does.

**Human control.** Permission approval with a per-tool preview (Allow / Always / Deny),
permission modes including plan mode with an editable plan, composed questions
(`AskUserQuestion`) with tabs and multi-select, side-by-side diffs in the webview or in the
Visual Studio diff viewer, `@`-mentions with fuzzy file completion, and files dropped on the
composer going in as their paths, exactly as pasting them does.

**Transparency.** This is where the Cockpit earns its name, and most of it has no
equivalent in other Claude Code front-ends:

- **The prompt cache as something you manage.** Hit rate, read and write volumes, an
  **estimated savings** figure (what the cache-read tokens would have cost at the full input
  rate), and a **cache life** countdown over the 1 h TTL. Opt in to **keep cache alive** and
  the host re-arms that TTL before it lapses with a minimal headless turn — so stepping away
  from a large session doesn't mean paying a full cache re-write on the next prompt.
- **Where the context went.** Context injected per tool, ranked by tokens with call counts,
  MCP servers grouped — so a window that fills faster than expected names its own culprit.
- **A counter that outlives the session.** All-time tokens sent, received and total across
  every project on this machine, with a per-day history, built from an incremental rollup of
  the CLI's transcripts.
- **A context guard that proves before it compacts.** Past 80% of the window (checked on
  every API call, mid-turn included) Claude is asked, inside the running turn, to save what it
  needs to resume — following the repository's directives, and its context-saving skill if it
  has one — and to end with a line whose format and value the Cockpit dictates. Only that exact
  line unlocks `/compact`, the compaction counts only when the CLI reports the context shrank,
  and the paused task is then resumed. Anything else stops it **without** compacting and says
  why. On by default; switch and threshold in `Tools > Options > Tootega Cockpit > Session`.
- **Session activity.** Duration, turn count, and **peak** context — the high-water mark,
  not just the current reading, so the spike that triggered compaction stays visible.
- Subscription limits (session, weekly, per-model) read from the same OAuth `/usage` API the
  CLI itself uses, plus — opt-in — a local OpenTelemetry receiver that aggregates what the
  CLI reports.

The USD figures are the equivalent API price computed locally and are labelled as estimates;
on a subscription you are not charged them. Transcript-derived figures cover this machine
only.

**Writing aid.** An inline spell-checker (Hunspell, pt-BR + EN, flags only what is wrong in
both) that marks and never auto-corrects, a suggestions dropdown, voice dictation with live
partials, and optional AI correction of dictated text.

**Credentials.** API keys live in the Windows Credential Manager, not in a file — a store
you can inspect and revoke through a normal Windows UI. Enrolment secrets are rendered as
inline SVG QR codes, so they never touch disk.

## Settings

`Tools > Options > Tootega Cockpit`, grouped as:

- **Advanced** also holds the CLI paths (Claude, Codex, Antigravity, GitHub Copilot) and the
  optional local Tootega engine. The agent itself is chosen per conversation in the panel's
  **Agent** picker; **Session** has a default model and effort for each of them.
- **Session** — model (default `claude-opus-5-5`, natively 1M), effort, permission mode,
  agents, task tools, auto-resume, auto-save before read/write. The permission mode is
  always passed to the CLI, `default` included: since CLI 2.1.285 a `-p` session with no
  mode starts in auto on third-party providers or with telemetry off. **Enable task tools**
  (off by default) starts the CLI with `CLAUDE_CODE_ENABLE_TODO_TOOLS=1` — since CLI 2.1.268
  TodoWrite/Task* only exist up to Opus 4.7 / Sonnet 4.6, so without it the Tasks panel
  stays empty on the newer models.
- **Interface** — notifications, expansion defaults, timeline verbosity, spell check, your
  display name, and the title bar button.
- **Voice** — ffmpeg path, dictation language, post-dictation correction.
- **Advanced** — internal model, quiet directive, custom system prompt, OTEL receiver, debug
  logging.

The **quiet directive** leads the text appended to the CLI's system prompt, before the
question-language rule and your own text: it tells the agent not to narrate the execution and
not to close with a report or summary. It has no on/off switch — an empty box injects nothing.

The agent's behaviour is the same in both editors. The session defaults are not: this
port starts on a working configuration (Opus 5.5, `high` effort, `bypassPermissions`)
where the VS Code extension leaves model, effort and permission mode at `default`.

## Building from source

```powershell
./build.ps1                 # build + tests
./build.ps1 -Deploy         # also install into the experimental instance
./build.ps1 -SkipTests
./pack.cmd                  # bump, build Release, drop the .vsix in Dist\
```

Use the Visual Studio MSBuild, not `dotnet build` — the VSIX project is a classic
(non-SDK) csproj and the .NET SDK cannot resolve its VSSDK references. `build.ps1` finds
the right MSBuild and `vstest.console.exe` through `vswhere`.

The React bundle is built by the `BuildWebView` MSBuild target, so it can never be stale
relative to its sources; it is skipped when Node is missing, so a C#-only contributor needs
no JavaScript toolchain.

More in [`docs/building.md`](docs/building.md).

## Documentation

| Document | What is in it |
|---|---|
| [`docs/architecture.md`](docs/architecture.md) | The two bridges, threading rules, what the port substituted and why |
| [`docs/building.md`](docs/building.md) | Build, test, debug, package and publish |
| [`docs/troubleshooting.md`](docs/troubleshooting.md) | Menus missing, package not loading, CLI not found, logs |
| [`CHANGELOG.md`](CHANGELOG.md) | Release history |
| [`CLAUDE.md`](CLAUDE.md) | Directives for anyone — human or agent — working in this repository |

## Privacy

The extension talks to the agent CLIs on your machine — Claude Code, Codex, Antigravity,
GitHub Copilot — and, through each of them, to that vendor's endpoints. It has no telemetry of its own and phones home to nobody. The optional OTEL
receiver listens on localhost and aggregates only what the CLI itself reports.

## Licence

MIT — see [`LICENSE`](LICENSE). Third-party components and their licences are listed in
[`THIRD-PARTY-NOTICES.md`](THIRD-PARTY-NOTICES.md).
