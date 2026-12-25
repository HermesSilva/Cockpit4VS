using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Tootega.Cockpit.Cli;
using Tootega.Cockpit.Protocol;
using Tootega.Cockpit.Stats;
using Tootega.Cockpit.Util;
using CockpitSession = Tootega.Cockpit.Session.Session;

namespace Tootega.Cockpit.Host
{
    /// <summary>
    /// What the panels show about one bridged agent (Codex, Antigravity, Copilot): its models,
    /// account, limits and MCP servers — all from the agent itself, through its bridge. The
    /// Claude counterparts are spread over <see cref="ModelCatalog"/>, <see cref="UsageMonitor"/>
    /// and <see cref="ExtensionsBroker"/>; here one binary answers everything. One broker per
    /// agent, since each has its own catalogue and its own account.
    /// </summary>
    internal sealed class AgentBroker
    {
        private readonly string _engine;
        private readonly string ModelsKey;
        private readonly string DefaultModelKey;

        /// <summary>Until the catalogue answers; then each model brings its own list.</summary>
        private static readonly string[] FallbackEfforts = { "low", "medium", "high", "xhigh" };

        private readonly StateStore _state;
        private readonly Func<string> _cliPath;
        private readonly Action<HostMessage, string> _post;

        private List<BridgeModel> _models;
        private bool _modelsTried;

        public AgentBroker(string engine, StateStore state, Func<string> cliPath, Action<HostMessage, string> post)
        {
            _engine = engine ?? throw new ArgumentNullException(nameof(engine));
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _cliPath = cliPath ?? throw new ArgumentNullException(nameof(cliPath));
            _post = post ?? throw new ArgumentNullException(nameof(post));
            // The keys the VS Code extension uses too, one pair per agent.
            ModelsKey = engine + "Models";
            DefaultModelKey = engine + "DefaultModel";

            _models = _state.Get<List<BridgeModel>>(ModelsKey) ?? new List<BridgeModel>();
            RegisterContexts();
        }

        private Task<T> AskAsync<T>(string cwd, string what, params string[] extra) where T : class =>
            AgentBridge.QueryAsync<T>(_engine, _cliPath(), cwd, what, extra);

        private sealed class ModelsAnswer { public List<BridgeModel> Models { get; set; } }
        private sealed class McpAnswer { public List<McpServerInfo> Servers { get; set; } }
        private sealed class DeleteAnswer { public int Deleted { get; set; } }

        private sealed class UsageAnswer
        {
            public bool LoggedIn { get; set; }
            public string AuthMethod { get; set; }
            public string Email { get; set; }
            public string OrgName { get; set; }
            public string Plan { get; set; }
            public UsageBucket FiveHour { get; set; }
            public UsageBucket SevenDay { get; set; }
            public List<ScopedBucket> WeeklyScoped { get; set; }
            public List<PlanBucket> PlanBuckets { get; set; }
            public string Error { get; set; }
        }

        // ---- Models ----

        /// <summary>Asks for the catalogue once per IDE session. True when it brought one.</summary>
        public async Task<bool> RefreshModelsAsync(string cwd, bool force = false)
        {
            if (_modelsTried && !force) return false;
            _modelsTried = true;

            var answer = await AskAsync<ModelsAnswer>(cwd, "models").ConfigureAwait(false);
            if (answer?.Models == null || answer.Models.Count == 0) return false;

            _models = answer.Models;
            _state.Set(ModelsKey, _models);
            RegisterContexts();
            return true;
        }

        private void RegisterContexts()
        {
            foreach (var model in _models)
                if (model.ContextTokens.GetValueOrDefault() > 0)
                    CostModel.RegisterModelContext(model.Id, model.ContextTokens);
        }

        /// <summary>
        /// The agent's own default, seen at a session's start: its config may name one the
        /// catalogue does not. True when it changed. An agent that does not say which model it
        /// runs reports its own id, which is no model.
        /// </summary>
        public bool ObserveDefault(string model)
        {
            if (string.IsNullOrEmpty(model) || model == _engine || _state.GetString(DefaultModelKey) == model) return false;
            _state.Set(DefaultModelKey, model);
            return true;
        }

        private string DefaultModel() =>
            _state.GetString(DefaultModelKey) ?? _models.FirstOrDefault(m => m.IsDefault)?.Id;

        private BridgeModel ActiveModel(CockpitSession session)
        {
            var picked = session.Model();
            var id = string.IsNullOrEmpty(picked) || picked == ModelCatalog.DefaultModelId ? DefaultModel() : picked;
            return _models.FirstOrDefault(m => m.Id == id);
        }

        public string DefaultEffort(CockpitSession session) => ActiveModel(session)?.DefaultEffort;

        /// <summary>
        /// Turns the panel's config into this agent's conversation's: its models and effort
        /// levels. No agent publishes a price, so that column stays empty. Until an agent's
        /// catalogue answers, the tab offers only its default and a typed id.
        /// </summary>
        public void Fill(SessionConfig config, CockpitSession session)
        {
            // A model the catalogue names with no levels has none to pick (Antigravity's orchestrators).
            var active = ActiveModel(session);
            var efforts = active != null ? (active.Efforts ?? new List<string>()) : null;

            config.Models = new List<string> { ModelCatalog.DefaultModelId };
            config.Models.AddRange(_models.Select(m => m.Id));
            config.ModelMeta = _models.ToDictionary(
                m => m.Id, m => new ModelMeta { Label = m.Label, ContextTokens = m.ContextTokens, MaxContextTokens = m.MaxContextTokens }, StringComparer.Ordinal);
            config.DefaultModel = DefaultModel();
            config.DefaultEffort = DefaultEffort(session);
            config.Efforts = new List<string> { "default" };
            config.Efforts.AddRange(efforts != null ? (IEnumerable<string>)efforts : FallbackEfforts);
        }

        // ---- Panels ----

        /// <summary>Null when the agent did not answer: not installed, which the CLI status says.</summary>
        public async Task<bool?> LoggedInAsync(string cwd) =>
            (await AskAsync<UsageAnswer>(cwd, "account").ConfigureAwait(false))?.LoggedIn;

        public async Task SendUsageAsync(string tabId, string cwd)
        {
            var answer = await AskAsync<UsageAnswer>(cwd, "usage").ConfigureAwait(false)
                         ?? new UsageAnswer { Error = _engine };
            var live = answer.FiveHour != null || answer.SevenDay != null || answer.PlanBuckets?.Count > 0;

            _post(HostMessages.UsageData(new UsageData
            {
                Account = new UsageAccount
                {
                    LoggedIn = answer.LoggedIn,
                    AuthMethod = answer.AuthMethod,
                    Email = answer.Email,
                    OrgName = answer.OrgName,
                    Plan = answer.Plan,
                },
                Buckets = new UsageBuckets
                {
                    FiveHour = answer.FiveHour,
                    SevenDay = answer.SevenDay,
                    WeeklyScoped = answer.WeeklyScoped,
                    Plan = answer.PlanBuckets,
                },
                Source = live ? "api" : "estimate",
                SourceError = live ? null : answer.Error,
                // Nothing to install: the limits come from the agent or not at all.
                TrackingEnabled = true,
                GeneratedAt = DateTime.UtcNow.ToString("o"),
            }), tabId);
        }

        public async Task SendMcpAsync(string tabId, string cwd)
        {
            _post(HostMessages.McpBusy(true), tabId);
            try
            {
                var answer = await AskAsync<McpAnswer>(cwd, "mcp").ConfigureAwait(false);
                _post(HostMessages.McpData(new McpData
                {
                    Servers = answer?.Servers ?? new List<McpServerInfo>(),
                    GeneratedAt = DateTime.UtcNow.ToString("o"),
                }), tabId);
            }
            finally
            {
                _post(HostMessages.McpBusy(false), tabId);
            }
        }

        /// <summary>
        /// Deletes conversations in the agent itself: our transcript is only a copy of them.
        /// </summary>
        public async Task DeleteAsync(string cwd, IReadOnlyList<string> ids)
        {
            // In batches, because the ids travel on a command line cmd.exe caps at 8191 chars.
            for (var i = 0; i < ids.Count; i += 100)
            {
                var batch = ids.Skip(i).Take(100).ToList();
                var answer = await AskAsync<DeleteAnswer>(cwd, "delete", "--ids", string.Join(",", batch))
                    .ConfigureAwait(false);
                Log.Info(_engine + ": " + (answer?.Deleted ?? 0) + "/" + batch.Count + " conversation(s) deleted");
            }
        }
    }
}
