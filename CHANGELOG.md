# Changelog

All notable changes to Tootega Cockpit for Visual Studio.

Versions before 1.0.18 were internal builds produced while porting the extension from VS
Code, and are not listed individually — nothing shipped from them. `pack.cmd` bumps the
build number on every run, so the number here is the one that was published, not the count
of builds it took to get there.

## Unreleased

## 1.0.83 — 2026-12-25

- **Added:** the Hub checks project and user skills against the limits of the supported agents
  and offers to open a new conversation with the active agent to fix any problems, with your
  permission.
- **Added:** Account & Usage shows GitHub Copilot's available plan quotas, request counts and
  reset dates.

## 1.0.82 — 2026-12-25

- **Added:** four agents, one cockpit — Google's **Antigravity** (`agy`) and **GitHub Copilot**
  (`copilot`) join Claude Code and Codex in the **Agent** picker, per conversation, side by side.
  A conversation on either one has streaming text and thinking, tool cards with diffs, approvals,
  the agent's questions, plan mode with an approval before anything runs, images, `/compact`, the
  context meter, resume, and the AI export. Each signs in through its own official CLI; the
  Cockpit never sees the credentials. They need Node.js on the `PATH`, as Codex does.
- **Added:** the Model picker lists the models of the conversation's agent — Antigravity's with
  their thinking levels as the Effort, Copilot's with the multiplier each one costs in the plan.
  Account & Usage shows the agent's own account, and for Antigravity the plan and its 5-hour and
  weekly limits.
- **Added:** the Hub names the CLI in use with its version, tells you when it is missing or
  signed out, and installs, updates and signs in from there. Antigravity is found in its
  installer's folder even when that is not on the `PATH`.
- **Added:** options for each new agent — CLI path under *Advanced*, default model and effort
  under *Session*.
- **Added:** every saved context in the Hub is tagged with the agent that wrote it, Claude
  included.
- **Added:** when the folder still has only a `CLAUDE.md`, the Hub offers to rename it to
  `AGENTS.md` and to link `.agents/skills` to `.claude/skills`, so the folder serves every agent.
  Nothing is overwritten: an existing destination is reported instead.
- **Changed:** a conversation of another vendor's agent is never priced, whatever its model is
  called: Antigravity and Copilot serve Claude models on their own plans, and Claude's price
  table would be wrong there.
- **Changed:** the README, the Marketplace page and the extension description present the four
  agents.
- **Fixed:** Account & Usage named every plan after Claude or ChatGPT ("Claude Google AI Pro").
  The plan is now named for the agent of the conversation.
- **Known limits of the new agents:** a rewind removes the messages from the view, but
  Antigravity and Copilot keep remembering them (their protocol cannot cut a conversation, and
  the Cockpit says so once); a message sent while a turn runs waits for the next one; Copilot does
  not publish its account limits, the Cockpit's extra instructions do not reach it, and its
  protocol support is a public preview on GitHub's side; on Antigravity the AI export refuses a
  conversation longer than a command line can carry.
## 1.0.81 — 2026-12-22

- **Added:** follow Claude Code background commands in the *Cockpit: Background* Output pane.
- **Added:** hover over a Codex model’s context size to compare its default and maximum usable
  windows. The context bar reflects the active session. Cache reads accumulate across requests.

- **Added:** Codex CLI as a second agent. The new **Agent** picker, left of Model, chooses Claude
  Code or Codex per conversation, so conversations on different agents work side by side. Picking
  the other agent in a conversation that already started opens a new window; an empty one just
  switches. Codex conversations have streaming, tool cards with diffs, approvals, questions, plan
  mode, mid-turn messages, `/compact` and the context guard, skills, MCP, account limits, rewind,
  resume, subagents and the AI export. They need Node.js on the `PATH`.
- **Added:** the top of the hub always names the CLI in use with its version, or says it is not
  installed or not signed in, with the button that fixes it.
- **Added:** options *Codex CLI path*, *Codex model* and *Codex effort*. Saved Codex contexts are
  listed with Claude's, with a badge.
- **Changed:** the *Agents & workflows* checkbox left the panel. It is now only the *Allow agents*
  option, off by default, for both agents.
- **Changed:** the *Engine* category left the options page. The CLI paths and the local Tootega
  engine moved to *Advanced*, and the *Engine* option is gone: the agent is chosen in the panel.

## 1.0.80 — 2026-11-27

- **Changed:** usage window. The *Current session* row is hidden while the account has no figure
  for it, instead of showing an empty bar with "n/a". The weekly rows are unchanged.
- **Fixed:** reopened sessions show the context guard and compactions as banners. The context
  guard's messages no longer come back as prompts you never typed, and the compaction summary
  no longer shows as your own prompt. The guard banner (with how far the context was compacted
  and whether the task was resumed) and the compaction banner are rebuilt from the transcript,
  including a guard run that started in the middle of a turn. A guard run with no compaction
  after it is shown as stopped, not as still saving.
- **Fixed:** timeline replaced by a spinner. A new conversation could lose its text mid-turn to
  the big Cockpit loader — the window waited for a history that never comes for a conversation
  that started there.
- **Fixed:** opening the hub during the first seconds of a new conversation, before Claude Code
  had assigned it a session, could wipe the first prompt from that conversation's window.
- **Fixed:** prompt markers on the scroll bar. The markers bunched up at the top of the rail
  when the content above the prompts grew after they were measured (code highlighting, images,
  cards opening, a restored session). They now follow their prompts.
- **Fixed:** two or more hints at once. Only one hint is open at a time. A hint also closes when
  the list scrolls, the pointer leaves the window, the window is hidden or Visual Studio loses
  focus, and a click no longer leaves a hint that pops up again when you return to the window.

## 1.0.79 — 2026-11-09

- **Fixed:** Claude Fable 5.2 cost. `claude-fable-5-2` and `claude-mythos-5-2` (CLI 2.1.321) are
  now estimated at their own price — $8/$40 per Mtok, cache read $0.20 — instead of the older
  Fable rate ($10/$50, cache read $1), which overstated their cost.
- **Fixed:** fast mode cost. A request the CLI reports as run in fast mode (`usage.speed:
  "fast"`) is now estimated at the fast rate the CLI bills by: Fable/Mythos 5.2 $16/$80, Opus 5.5
  $8/$40 (cache read $0.40 on both), Opus 5 and 4.8 $10/$50. Models without a fast rate keep
  their standard price.

## 1.0.78 — 2026-10-31

- **Added:** context guard. When the context window passes **80%** — checked on every API call,
  so also in the middle of a long turn — Claude is asked, inside the running turn, to save what
  it needs to resume the work (following the repository's directives for memory and docs, and
  its context-saving skill if it has one) and to end its reply with a line whose format and
  value the Cockpit dictates. Only that exact line unlocks the compaction: the Cockpit then
  sends `/compact`, counts it as done only when the CLI reports that the context actually
  shrank, and asks Claude to resume the task it paused. A single banner in the timeline follows
  the run — saving, compacting, compacted (with the sizes), or stopped and why.
- **Added:** without a valid confirmation (after one stricter retry), with a compaction the CLI
  refused, or when you press Stop, the guard stops **without** compacting and tries again only
  after the context grows a few more points. The CLI's own auto-compaction stays as the safety
  net. On by default; **Tools > Options > Tootega Cockpit > Session** has the switch and the
  threshold (50–95, default 80).

## 1.0.77 — 2026-10-31

- **Changed:** the Marketplace page and the README now show the Cockpit in action — a recorded
  turn at the top and screenshots of the timeline, the permission diff, composed questions,
  usage and limits, and the exported timeline in a browser. They show only the Cockpit panel,
  which is the same interface in Visual Studio. The overview also stops saying the transcript
  exports only to Markdown: the self-contained HTML export is there too.
- **Fixed:** in code blocks, a long language label (`TYPESCRIPT`, `POWERSHELL`) no longer runs
  under the copy button.

## 1.0.76 — 2026-10-31

- **Fixed:** the exported timeline (`.cockpit\TimeLine\*.html` and the HTML export) works in the
  browser. Tool cards were saved without their content, so they could not be opened; the
  capture now opens every closed card, captures, and closes exactly those again, leaving the
  panel as it was. In the file, **Show more / Show less** expands a long prompt, the **copy**
  buttons copy the prompt's text, the answer's Markdown or a code block, and an attached image
  enlarges on click (Esc closes).
- **Fixed:** the same snapshot no longer pins the last prompt over the page, drops buttons that
  only work inside Visual Studio (rewind, *View*, the file chips), opens external links in a new
  tab, points file links at the solution folder instead of the `TimeLine` folder, removes the
  chevron from cards with nothing to open, makes the task checklist collapsible and prints
  prompts in full. An auto-save overlapping a manual export no longer leaves cards open.

## 1.0.75 — 2026-10-27

- **Changed:** the composer accepts text the host inserts on its own, without a request — the
  message the VS Code extension uses for files dropped without Shift. Nothing changes in Visual
  Studio, whose panel receives drops directly; it keeps the shared composer and wire contract in
  step with the VS Code extension.

## 1.0.74 — 2026-10-26

- **Changed:** a file dragged over the panel is now handled by the composer alone, before any
  other listener in the page sees it. Nothing changes in Visual Studio; it keeps the shared
  composer in step with the VS Code extension, where this is what lets a drop work without Shift.

## 1.0.73 — 2026-10-26

- **Changed: the whole panel accepts dropped files**, not just the input — the paths still go
  into the prompt.

## 1.0.72 — 2026-10-26

- **Added: drop files on the composer.** Dragged from the Windows file manager onto
  anywhere on the input, their real paths go into the prompt, exactly as pasting the same
  files does. A drop with no file behind it (an image dragged
  from a browser) is saved under `%TEMP%\cockpit-drops\` and pointed at instead.
- **Fixed: copy from the conversation.** The browser's own context menu is off in the panel,
  so right-click offered nothing, and Ctrl+C on the timeline was unreliable. Selecting text
  and pressing **Ctrl+C**, or right-clicking it and choosing **Copy**, now copies it.
- **Removed:** the unused editor-selection plumbing (the composer chip never appeared in
  Visual Studio, and the host-side reader and message are gone with it).

## 1.0.71 — 2026-10-22

Reviewed against Claude Code CLI 2.1.287 → 2.1.308. The wire contract is unchanged (the one
new field, `thinking_display` on stream events, is harmless); everything else in that window
arrives with the `claude` binary.

- **Changed: thinking is a card now.** The "Show thinking / Hide thinking" link became a
  collapsible 💭 card shaped like the tool cards: one header line with the size of the
  reasoning, a *Thinking…* status and the in-progress stripe while the model is still
  reasoning, and the body only when opened (with its own scroll, like a tool body). The
  *Expand thinking blocks* option still decides whether it starts open. The HTML export treats it as
  any other card.
- **Changed: the Hub's button bar lost Plugins and Credentials vault.** The vault is still one
  click away from the 🔐 button beside the composer. The plugins manager has no other entry
  point, so it is out of reach for now — manage plugins with `claude plugin …` in a terminal.
- **Fixed: cost estimate for the newer 5.x models.** Sonnet 5.5 reads cache at $0.10/MTok
  since CLI 2.1.296, not $0.20; Fable/Mythos 5.1 at $0.25, not the family's $1. Haiku 5.5
  (2.1.293, $0.10/$0.50) is the first model with a **long-prompt tier**: once a request's
  prompt (input + cache read + cache write) passes 100K tokens, the whole request — output
  included — is billed at $0.50/$2.50. The estimate now applies that per request, never on a
  session total.

## 1.0.70 — 2026-10-15

- **Added: the timeline is auto-saved as HTML at the end of every turn.** When a prompt
  finishes, the panel writes a self-contained snapshot to `.cockpit\TimeLine\<tab title>.html`
  under the workspace, overwriting the same file each turn — one up-to-date file per
  conversation, named after the tab. The capture reuses the existing direct-export path (the
  live DOM, with expandable tool cards), so nothing is re-rendered; the file is not opened in
  the editor, to avoid stealing focus every prompt. A **Save timeline** button at the end of
  the timeline triggers the same save on demand.
- **Fixed: model discovery, usage, and voice now work under every login type, not just a
  subscription `/login`.** The Cockpit read the OAuth token only from
  `~/.claude/.credentials.json`, which a long-lived `claude setup-token` login never writes —
  its token lives in the `CLAUDE_CODE_OAUTH_TOKEN` environment variable — and it ignored
  `CLAUDE_CONFIG_DIR`. Under those logins the model picker stayed frozen on its cached
  catalogue, usage was blank, and dictation/voice went dead while the CLI itself worked.
  Credential resolution now follows the CLI's documented precedence (`ANTHROPIC_AUTH_TOKEN`,
  then `CLAUDE_CODE_OAUTH_TOKEN`, then `claudeAiOauth.accessToken` at `%CLAUDE_CONFIG_DIR%`
  when set) from `ClaudeHome`, shared by every direct Anthropic call.

## 1.0.68 — 2026-09-30

Reviewed against Claude Code CLI 2.1.266 → 2.1.286. Almost everything in that window
(sandbox, MCP, plugins, gateway, Remote Control, artifacts, terminal UI) arrives with the
`claude` binary; what follows is the part that touches this extension's surface.

- **Fixed: the "default" permission mode is now sent to the CLI instead of being left out.**
  Since CLI 2.1.285, a `-p` session with no mode configured starts in **auto** on third-party
  providers (Bedrock, Vertex, Foundry, gateways) or with telemetry off. The extension omitted
  `--permission-mode` when the dropdown said "default", so in those setups the panel showed
  "default" while the CLI was running its auto-mode classifier. Every mode is now passed
  explicitly. (The CLI's own help now calls it `manual`; `default` is still accepted, and it
  is the only name older CLIs know.)
- **Fixed: Bypass no longer shows permission cards.** Some CLI checks reach the host even
  under `--permission-mode bypassPermissions` — `blockReadsOutsideWorkingDirectories` (CLI
  2.1.271+) and any Bash line the checker cannot fully analyse (`find -exec`, wildcards,
  chained `cd`) — and arrived as an ordinary approval card, breaking the dropdown's promise.
  With the tab on Bypass the extension now answers those itself. `AskUserQuestion` is exempt
  (it is a question to you, not a permission), and `ExitPlanMode` still saves the plan file
  before it is approved.
- **Fixed: cost estimate for Claude Opus 5.5 and Sonnet 5.5.** Both were priced as their
  family (Opus $5/$25, Sonnet $3/$15). Opus 5.5 (CLI 2.1.280, now the default Opus) is $4/$20
  and Sonnet 5.5 (2.1.284) is $2/$10, both with a flat $0.20/MTok cache read — so the
  estimate ran 25–50% high.
- **Changed: the default model is now `claude-opus-5-5`** (was `claude-opus-5[1m]`). Opus 5.5
  is the CLI's default Opus since 2.1.280, cheaper than Opus 5, and natively 1M, so it needs
  no `[1m]` suffix. Only affects installs that never changed the Model option.
- **Added: Enable task tools** (Tools → Options → Tootega Cockpit → Session, off by default).
  Since CLI 2.1.268 the task tools (TodoWrite, TaskCreate/Update/List) are only offered up to
  Opus 4.7 / Sonnet 4.6, so on the newer models the Tasks panel stays empty. On, the CLI is
  started with `CLAUDE_CODE_ENABLE_TODO_TOOLS=1` from the next spawn.
- **Added: `/output-style`** in the slash-command catalog (CLI 2.1.269 — lists or switches
  output styles, and works in headless sessions).
- The engine environment (`MAX_THINKING_TOKENS`, `CLAUDE_CODE_ENABLE_AUTO_MODE`, the new
  todo flag) moved from `CliProcessManager` into `CliArguments.Environment`, next to the
  argument list, so it is covered by tests.

## 1.0.67 — 2026-09-21

- **Fixed: second half of the 1.0.66 typing fix — the prompt marks beside the scrollbar were
  still re-measuring the whole transcript whenever the composer changed height.** Growing the
  input by a line shrinks the scroll viewport, which fires the `ResizeObserver` on the marker
  rail; that handler did a `querySelector` plus a `getBoundingClientRect` for every prompt in
  the conversation — O(n) with a forced layout, on the typing path.

  The pass is now split in two. Measuring (where each prompt sits inside the content) only
  runs when the prompts themselves change; projecting those offsets onto the rail is pure
  arithmetic and is all a resize needs, because growing the composer moves the thumb but not
  the prompts. The `ResizeObserver` is also no longer torn down and rebuilt on every stream
  delta, its rAF throttle now actually coalesces to one pass per frame, and an unchanged
  projection reuses the previous array so the markers stop re-rendering for nothing.

## 1.0.66 — 2026-09-21

- **Fixed: typing in the prompt editor got slower as the conversation grew, to the point of
  being unusable — and worst while the agent was running.** Three separate costs were paid on
  every keystroke, each of them proportional to the size of the transcript.

  The auto-resize of the input wrote `height:'auto'` and then read `scrollHeight`. That pair
  forces a synchronous reflow of the whole document, and the composer is a flex sibling of the
  timeline, so the browser re-measured the entire conversation twice per character. The height
  now comes from the highlight mirror — same text, same font and padding, already laid out —
  and is only written when it actually changes, so an ordinary keystroke touches no style at all.

  Nothing was memoised, so every stream-json delta re-rendered the full component tree: a fresh
  `groupItems()` plus a Markdown parse and a highlight.js pass over every message in the
  transcript, and the composer along with it. `Timeline` and `Composer` are now `memo`-wrapped,
  and the handlers and empty-list props they receive were made referentially stable so the memo
  actually holds while a turn streams. That is why the slowdown was at its worst with the agent
  running: the stream and the keyboard were competing for the same main thread.

## 1.0.65 — 2026-09-16

- **Fixed: the 1.0.64 fix did not actually reach the file — every tool card still exported
  empty.** Expanding the cards before the capture was right, but waiting two animation frames
  for it to take effect was not. Each card re-syncs its own open state in an effect that React
  runs after the commit, and mounting the bodies costs a further render, so two frames land in
  the middle of the sequence — measured in Chromium, a timeline of 81 cards had 0 bodies in the
  DOM after two frames and all 81 after three. The export now waits for the result instead of
  for a delay: it polls until the number of mounted bodies stops growing, with a ceiling so an
  unexpected state cannot hang the export.

## 1.0.64 — 2026-09-16

- **Fixed: the exported HTML was missing the content of every collapsed tool card.** The
  snapshot is captured from the live DOM, and the timeline only mounts a card's body while
  the card is open — so a `Read`, `Grep` or `Write` the user had not expanded was written out
  as a header with nothing behind it. Not hidden: absent. The export now expands every card
  for the duration of the capture and restores the user's own view afterwards, so the whole
  conversation reaches the file regardless of what was open on screen.
- **Fixed: tool cards can be opened again in the exported file.** They used to be frozen at
  whatever state the panel was in, because the header was a `<button>` whose handler could not
  survive serialisation. Each card — and each thinking block — is now rewritten as a native
  `<details>`/`<summary>`, so the reader expands and collapses them in any browser with no
  JavaScript. They are written out closed: a document that opens with every tool call
  unrolled is unreadable. A card with no body (a tool still running) is left alone rather
  than turned into a chevron that reveals nothing.
- The card bodies lost the `max-height: 50vh` inner scrollbar in the export. It earns its
  place in a fixed-height panel and hides content in a document that scrolls with the page.

## 1.0.62 — 2026-09-13

- **Changed: the direct export writes an HTML snapshot of the timeline instead of Markdown.**
  The Markdown build was a second, parallel implementation of the rendering: it re-derived
  the conversation from the timeline items, so anything the components drew that it did not
  know about — tool cards, activity rows, attached images, the theme — simply did not exist
  in the exported file. The export is now captured from the live DOM, together with the
  stylesheet rules and the theme variables `VsThemeBridge` publishes, so what lands on disk
  is the conversation as it looks on screen, down to which cards are expanded. Because it is
  a capture and not a re-rendering, it cannot drift from the components as they change.
- **Changed: the exported file is self-contained.** Images are inlined as base64 —
  attachments (already data URLs) and the activity icon served by the host — so a single
  `.html` opens offline with no companion folder. The text stays selectable and searchable,
  which a screenshot would not.
- Interactive affordances are neutralised in the snapshot: buttons become spans (keeping
  their classes, since many of them *are* the card headers), inputs are dropped and inline
  handlers are stripped. A read-only document should not offer controls that do nothing.
- **"Generate document with AI" still produces Markdown.** There the CLI rewrites the
  conversation into prose, and the source has to be text rather than markup. When the
  snapshot cannot be captured the export fails instead of silently falling back to Markdown:
  handing over a different format than the one requested is worse than an error.

## 1.0.61 — 2026-09-08

- **Fixed: sessions were invisible for any project whose path contains a space or an accent.**
  `EncodeCwd` replaced only `:` `\` and `/`, but the CLI replaces *every* non-alphanumeric
  character when it names the folders under `~/.claude/projects`. A cwd like
  `F:\Estudo Cobol` was therefore encoded to a folder that never existed, so `ListSessions`
  came back empty and every live tab showed "0 msgs" — it looked like the project had no
  history rather than like the extension was reading the wrong folder. Every non-alphanumeric
  character now collapses to a single `-`, never merged, matching the real folder names.
- **Fixed: session lookup tolerates the drive letter's case.** Visual Studio hands the cwd as
  `F:\` or `f:\` interchangeably and the CLI keeps whichever case it saw first, so an
  exact-match lookup could still miss. `ProjectDirectory` now falls back to a case-insensitive
  scan — a no-op on Windows, and the real fix on a case-sensitive filesystem. The path's own
  casing is deliberately preserved: lowercasing it would have been the shorter fix but breaks
  `CrediSIS` and `Cockpit`.

## 1.0.60 — 2026-09-08

- **Curated hints for the slash commands the CLI added through 2.1.265.** `slashCatalog.ts`
  gained `/diff` (2.1.260), `/advisor` (2.1.260), `/reload-plugins` (2.1.260) and
  `/skill-doctor` (2.1.261), with categories and descriptions. These already worked —
  uncatalogued commands fall through to "Other" and get an AI-researched description — so
  this only replaces that fallback with a curated label.
- **Fixed: the slash-research built-in list had drifted from the catalog.**
  `SlashCommandResearch`'s `BuiltIn` set exists so commands the webview already documents
  don't spend an AI round-trip on a description. It had not been updated when the catalog
  grew in 1.0.59, so `/fork`, `/theme`, `/cd`, `/goal`, `/loop`, `/workflows`, `/web-setup`,
  `/stats`, `/insights` and `/tasks` were each researched once despite the hint already
  being on hand. Now synced with the catalog, including the four new commands.
- **Documentation: the Transparency section now covers what the port actually ships.** It
  had been compressed to one sentence, which undersold it — estimated cache savings, the
  opt-in keep-alive that re-arms the 1 h TTL, context injected per tool, the all-time
  machine-wide token counter, and peak context alongside duration and turn count all exist
  here (`CacheKeeper`, `DailyTokensCounter`, `UsageAggregator.ByTool`, `StatsAggregator`).
- **Documentation: the shared screenshot folder is written down.** Images for the family
  live in the base repo's `images/` and are referenced by absolute URL; this repo keeps
  none. Records why `publishManifest.json` `assetFiles` cannot serve that purpose, and why
  the listing still ships without screenshots.

## 1.0.59 — 2026-08-26

- **Fixed: Markdown export now carries the whole conversation, following the timeline's expand
  state.** The direct export dropped every tool card and ignored whether the timeline was
  expanded, so a document could come out with the questions and answers but none of the work
  between them. `buildConversationMd` (`webview/src/util/exportMd.ts`) now takes the same
  `showThinking` / `expandTools` flags the timeline receives: reasoning and tool cards export
  open (input and result in fenced blocks) when the UI shows them open, and collapse to a
  one-line header otherwise. User and assistant turns are always included.
- **Curated slash-command hints for the current CLI surface.** `slashCatalog.ts` gained `/fork`,
  `/theme`, `/cd`, `/goal`, `/loop`, `/workflows`, `/web-setup`, `/stats`, `/insights` and
  `/tasks` (with categories and descriptions), so they show a friendly hint in the autocomplete
  instead of falling into "Other". Commands outside the catalog still work.

## 1.0.58 — 2026-08-16

- **Fixed: closing a conversation's tab no longer stops the agent.** A tool window's teardown
  used to drop its tab and dispose the session, so closing the window with its X — or a layout
  change that tears the frame down — killed the running CLI mid-turn. It now only discards the
  webview; the conversation keeps running headless and stays in the hub, which reopens it onto
  the same live session. Only the deliberate route (the hub's close button / the `closeTab`
  message) stops the process, matching the VS Code base, where closing a `WebviewPanel` never
  ended the session.
- **Ask questions recover flattened Unicode.** The model occasionally emits a tool_use input with
  the escape flattened (`u00f3` instead of `ó`), which is valid JSON, so `JSON.parse` cannot fix
  it and an `AskUserQuestion` header/option showed up as `su00f3` for `só`. The Ask card and modal
  now repair it on display via `decodeFlattenedUnicode`, restricted to an orphan `uXXXX` in the
  Latin/punctuation ranges the model actually flattens — a real `\uXXXX` and tokens like `u0000`
  are left untouched.
- **Sending from the local composer takes back Remote Control.** Typing and sending while a remote
  device drives the conversation now turns Remote Control off first, so the wheel returns to the
  desktop instead of the two inputs fighting.

## 1.0.57 — 2026-08-14

- **@-mention now reaches live sessions, not just files.** Typing `@` in the composer lists the
  CLI's live named sessions first (read from `~/.claude/sessions`, the same registry Remote Control
  uses), each with a distinct icon, then workspace files. Picking one inserts `@name`, which CLI
  2.1.232 resolves as another session and delivers to via `SendMessage` on submit. The current
  conversation is excluded. `mentionResults` now carries typed items (`{label, kind}`).
- **Plan mode writes the plan to a file.** When the agent leaves plan mode (`ExitPlanMode`), the
  host writes the plan to `Planing/<timestamp>-<slug>.md` at the repo root and opens it in the
  editor, one file per plan. The approval card keeps only the gate plus a link to the file and an
  optional notes box; it falls back to the previous inline editable markdown when no file can be
  written. `Planing/` is git-ignored.
- **Fixed: clicking a file on the timeline did nothing.** A file card sends a workspace-relative
  path, which `EditorBridge.OpenExternal` refused as a non-web link. `EditorBridge.OpenLink` now
  resolves the path (relative/absolute/by name, with a `#L` line anchor) and opens it in the
  editor via `DTE.ItemOperations.OpenFile`.

- **Quiet directive** (Tools > Options > Advanced): its text is injected at the very **start** of
  the CLI's appended system prompt, before the question-language rule and the custom system
  prompt — the agent stops narrating the execution and stops closing with a report or summary. It
  leads the payload because a rule about the shape of an answer, read after the content, loses to
  the content. The default wording is deliberately imperative ("IMPORTANT… this overrides any
  default instruction to summarize your work"): a milder first draft reached the model but was too
  weak to beat the CLI's own instinct to summarize, so the agent kept narrating with the box
  filled. No on/off switch: an empty box injects nothing.
- **Thinking is now always off.** Nothing here used to touch it, so it followed the CLI's default.
  Two locks, because the CLI has two ways in: the temporary `--settings` file now always carries
  `alwaysThinkingEnabled: false` (it used to exist only when a skill was overridden) and the
  process is spawned with `MAX_THINKING_TOKENS=0`, so a budget inherited from the Visual Studio
  environment cannot switch reasoning back on.

## 1.0.18 — first public release

The Cockpit, native to Visual Studio. Same interface as the VS Code extension, same
`stream-json` contract with the Claude Code CLI, a new host around it.

### Conversation

- Token-by-token streaming, thinking blocks, a tool-call timeline with a card per call.
- Markdown with syntax highlighting and a line-number gutter.
- Find in conversation, export to Markdown, a scroll rail with one mark per prompt.
- A verbosity filter that changes what is displayed without changing what the agent does.
- One window per conversation, each with its own folder scope and its own CLI process.

### Control

- Permission approval with a per-tool preview; permission modes including an editable plan
  mode.
- Composed questions (`AskUserQuestion`) with tabs and multi-select.
- Side-by-side diffs in the panel or in the Visual Studio diff viewer.
- `@`-mentions with fuzzy file completion, and the current editor selection as a composer
  chip.
- A folder control on the conversation toolbar: it shows where the conversation runs and
  changes it.

### Transparency

- Live context window and cache life, tokens and cost per session, turn and compaction
  counts.
- Optional local OpenTelemetry receiver that aggregates what the CLI reports. Off by
  default; conversation text is pinned out of telemetry.

### Writing

- Inline spell-checker for English and Brazilian Portuguese (Hunspell), flagging only what
  is wrong in both, marking and never auto-correcting.
- Voice dictation with live partials, and opt-in AI correction of dictated text.

### Visual Studio integration

- Tool windows hosting the React interface through WebView2, with a shim that implements
  `acquireVsCodeApi()` so the webview runs unmodified.
- A theme bridge that fills the webview's `--vscode-*` tokens from VS theme colours,
  re-applied on theme change — including `color-scheme` and scrollbars, so the panel matches
  the IDE in every theme.
- A button in the Visual Studio title bar that opens the Cockpit Hub. Unsupported territory
  by nature, so it is optional, degrades to nothing, and is documented as such.
- Commands under **Extensions > Tootega Cockpit**, in **View > Other Windows** and on the
  Solution Explorer context menu; `Ctrl+Alt+C`, `Ctrl+Alt+N` and `Ctrl+Alt+.` carry over
  from VS Code.
- Settings in **Tools > Options > Tootega Cockpit**, with the same defaults as the VS Code
  extension.
- Vector icons through the VS ImageService, so they follow the theme.
- API keys in the Windows Credential Manager; enrolment secrets rendered as inline SVG.

### Deliberately different from the VS Code extension

- **English only.** No localisation layer, no catalogs, no locale switching.
- Substitutions where .NET had no equivalent: `WeCantSpell.Hunspell` for `hunspell-asm`,
  the Windows Credential Manager for `SecretStorage`, `QRCoder` for `qrcode`, and a raw
  `TcpListener` for the OTEL receiver. See [`docs/architecture.md`](docs/architecture.md).

### Known issues

- On some Visual Studio 2026 (18.x) installations, per-user extensions do not get their
  main-menu contributions merged, while context menus from the same extensions do. It
  affects extensions generally rather than this one. The title bar button, the Solution
  Explorer context menu and the keyboard shortcuts all still work. See
  [`docs/troubleshooting.md`](docs/troubleshooting.md).
