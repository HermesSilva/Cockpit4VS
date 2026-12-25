using System;
using System.Collections.Generic;
using System.Linq;
using Tootega.Cockpit.Cli;
using Tootega.Cockpit.Protocol;
using Tootega.Cockpit.Session;
using Tootega.Cockpit.Util;

namespace Tootega.Cockpit.Host
{
    /// <summary>
    /// The saved conversations: listing them, replaying one into a tab, and the destructive
    /// operations on them.
    ///
    /// The transcripts belong to the CLI. This class only reads them, and cuts them when the
    /// user asks — which is why renames are stored on our side instead of being written into
    /// someone else's file.
    ///
    /// Every operation takes the folder explicitly. Conversations are stored per folder by the
    /// CLI, and each tab has its own folder, so there is no single "current" one to fall back
    /// on — an implicit default would sooner or later delete from the wrong folder.
    /// </summary>
    internal sealed class SessionLibrary
    {
        private const string TitlesKey = "sessionTitles";

        private readonly SessionStore _store;
        /// <summary>
        /// The bridged agents' conversations, by engine: same transcript shape, each in its
        /// bridge's own folder.
        /// </summary>
        private readonly IReadOnlyDictionary<string, SessionStore> _bridged;
        private readonly StateStore _state;

        public SessionLibrary(SessionStore store, IReadOnlyDictionary<string, SessionStore> bridged, StateStore state)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _bridged = bridged ?? throw new ArgumentNullException(nameof(bridged));
            _state = state ?? throw new ArgumentNullException(nameof(state));
        }

        /// <summary>A store per bridged agent, each rooted at that agent's transcripts.</summary>
        public static Dictionary<string, SessionStore> BridgedStores() =>
            EngineIds.Bridged.ToDictionary(e => e, e => new SessionStore(AgentBridge.TranscriptsRoot(e)), StringComparer.Ordinal);

        /// <summary>The agent that owns a saved conversation. No agent can resume another's.</summary>
        public string EngineOf(string cwd, string sessionId) =>
            _bridged.FirstOrDefault(b => b.Value.Exists(cwd, sessionId)).Key ?? EngineIds.Claude;

        /// <summary>Where a bridge writes its agent's conversations of a folder.</summary>
        public string BridgeDirectory(string engine, string cwd) =>
            _bridged.TryGetValue(engine ?? string.Empty, out var store) ? store.ProjectDirectory(cwd) : null;

        /// <summary>
        /// The folder's conversations, every agent's in one list, each marked with its own, with
        /// any user rename applied.
        /// </summary>
        public IReadOnlyList<SessionInfo> List(string cwd)
        {
            var others = new List<SessionInfo>();
            foreach (var bridged in _bridged)
            {
                foreach (var session in bridged.Value.ListSessions(cwd))
                {
                    session.Engine = bridged.Key;
                    others.Add(session);
                }
            }

            var sessions = _store.ListSessions(cwd).Concat(others)
                .OrderByDescending(s => s.UpdatedAt, StringComparer.Ordinal)
                .ToList();
            var titles = Titles();
            if (titles.Count == 0) return sessions;

            foreach (var session in sessions)
            {
                if (titles.TryGetValue(session.Id, out var renamed)) session.Title = renamed;
            }

            return sessions;
        }

        /// <summary>The most recent conversation of any agent.</summary>
        public string LatestSessionId(string cwd)
        {
            var latest = _store.LatestSession(cwd);
            foreach (var store in _bridged.Values)
            {
                var mine = store.LatestSession(cwd);
                if (mine.Id != null && (latest.Id == null || mine.At > latest.At)) latest = mine;
            }

            return latest.Id;
        }

        private SessionStore StoreOf(string cwd, string sessionId) =>
            _bridged.Values.FirstOrDefault(s => s.Exists(cwd, sessionId)) ?? _store;

        public IReadOnlyList<HistoryItem> Transcript(string cwd, string sessionId)
        {
            return StoreOf(cwd, sessionId).LoadTranscript(cwd, sessionId);
        }

        public string TitleOf(string cwd, string sessionId)
        {
            if (Titles().TryGetValue(sessionId ?? string.Empty, out var renamed)) return renamed;
            return List(cwd).FirstOrDefault(s => s.Id == sessionId)?.Title;
        }

        /// <summary>
        /// Renames a conversation.
        ///
        /// Stored beside our own state rather than in the transcript: the file and its
        /// generated title belong to the CLI, and rewriting them would put us in the business
        /// of maintaining someone else's format.
        ///
        /// Keyed by session id alone, without the folder: the id is already unique across
        /// folders, and a rename should survive a conversation being resumed from elsewhere.
        /// </summary>
        public void Rename(string sessionId, string name)
        {
            if (string.IsNullOrEmpty(sessionId)) return;

            var titles = Titles();
            // An empty name is a reset, restoring whatever the CLI generated.
            if (string.IsNullOrWhiteSpace(name)) titles.Remove(sessionId);
            else titles[sessionId] = name.Trim();

            _state.Set(TitlesKey, titles);
        }

        /// <summary>Every conversation a bridged agent has in a folder, not just the ones the list shows.</summary>
        public List<string> BridgedIds(string engine, string cwd) =>
            _bridged.TryGetValue(engine ?? string.Empty, out var store)
                ? store.ListSessions(cwd, int.MaxValue).Select(s => s.Id).ToList()
                : new List<string>();

        public bool Delete(string cwd, string sessionId)
        {
            var deleted = StoreOf(cwd, sessionId).DeleteSession(cwd, sessionId);
            if (!deleted) return false;

            var titles = Titles();
            if (titles.Remove(sessionId)) _state.Set(TitlesKey, titles);
            return true;
        }

        /// <summary>
        /// Deletes every conversation of one folder.
        ///
        /// Only that folder's renames are forgotten with it; the other folders' conversations
        /// are still there and must keep their names.
        /// </summary>
        public int DeleteAll(string cwd)
        {
            var ids = List(cwd).Select(s => s.Id).ToList();

            var removed = _store.DeleteAllSessions(cwd) + _bridged.Values.Sum(s => s.DeleteAllSessions(cwd));

            var titles = Titles();
            var changed = false;
            foreach (var id in ids) changed |= titles.Remove(id);
            if (changed) _state.Set(TitlesKey, titles);

            return removed;
        }

        /// <summary>
        /// Rewinds a conversation to a prompt, dropping it and everything after.
        ///
        /// Irreversible, and it cuts the CLI's file — so it refuses rather than guessing when
        /// the target cannot be identified.
        /// </summary>
        public bool Rewind(string cwd, string sessionId, string uuid)
        {
            if (string.IsNullOrEmpty(sessionId) || string.IsNullOrEmpty(uuid)) return false;
            return StoreOf(cwd, sessionId).TruncateTranscriptAt(cwd, sessionId, uuid);
        }

        private Dictionary<string, string> Titles()
        {
            return _state.Get<Dictionary<string, string>>(TitlesKey)
                   ?? new Dictionary<string, string>(StringComparer.Ordinal);
        }
    }
}
