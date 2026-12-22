using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Tootega.Cockpit.Session
{
    /// <summary>
    /// Where a background task's output goes. The host decides the surface (Visual Studio: a
    /// "Cockpit: Background" pane in the Output window); the Session only reports
    /// begin, chunks, verdict. Port of BgOutputSink in src/session/BgOutputTail.ts.
    /// </summary>
    internal interface IBgOutputSink
    {
        void Begin(string id, string tool, string label, string command);
        void Write(string id, string chunk);
        void End(string id, string status, int? exitCode);
    }

    /// <summary>
    /// Tails the <c>.output</c> files the engine writes for background commands
    /// (run_in_background). Port of src/session/BgOutputTail.ts.
    ///
    /// The CLI already persists every background command's stdout/stderr to
    /// <c>%TEMP%\claude\&lt;project&gt;\&lt;session&gt;\tasks\&lt;task_id&gt;.output</c> and tells the
    /// agent to Read it for interim output. This does the same for the user: it reads only the
    /// bytes appended since the last look and hands them to the UI. Nothing here runs or
    /// controls the task — it is a read-only view of a file the engine owns.
    ///
    /// Threading: polls on thread-pool timers; reads of one tail are serialised by its lock.
    /// The callback only emits a protocol message, which the host marshals.
    /// </summary>
    internal sealed class BgOutputTail : IDisposable
    {
        private const int PollMs = 500;
        /// <summary>First look at a file that already holds a lot: show only its tail.</summary>
        private const int FirstReadMax = 16 * 1024;
        /// <summary>Per tick cap, so a chatty build cannot flood the webview channel.</summary>
        private const int TickReadMax = 64 * 1024;

        private static readonly Regex OutputPath = new Regex(@"Output is being written to:\s*(.+?\.output)\b", RegexOptions.Compiled);
        private static readonly Regex TaskId = new Regex(@"running in background with ID:\s*([\w-]+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex FileId = new Regex(@"([\w-]+)\.output$", RegexOptions.Compiled);

        private sealed class Tail
        {
            public string Path;
            public long Offset;
            public bool First = true;
            public readonly Decoder Decoder = new UTF8Encoding(false).GetDecoder();
            public Timer Timer;
            public readonly object Gate = new object();
        }

        private readonly Action<string, string> _onChunk;
        private readonly object _gate = new object();
        private readonly Dictionary<string, Tail> _tails = new Dictionary<string, Tail>(StringComparer.Ordinal);
        // Tasks whose output was already read to the end. Both task_updated and
        // task_notification end a task; without this the second one would re-read the whole file.
        private readonly HashSet<string> _drained = new HashSet<string>(StringComparer.Ordinal);

        public BgOutputTail(Action<string, string> onChunk)
        {
            _onChunk = onChunk;
        }

        /// <summary>Extracts the task id and the output path from a background launch's tool_result text.</summary>
        public static bool TryParseLaunch(string text, out string id, out string path)
        {
            id = null;
            path = null;
            if (string.IsNullOrEmpty(text)) return false;
            var p = OutputPath.Match(text);
            if (!p.Success) return false;
            path = p.Groups[1].Value.Trim();
            var t = TaskId.Match(text);
            if (t.Success) id = t.Groups[1].Value;
            else
            {
                var f = FileId.Match(path);
                if (f.Success) id = f.Groups[1].Value;
            }
            return id != null;
        }

        public void Start(string id, string path)
        {
            Tail tail;
            lock (_gate)
            {
                if (_tails.ContainsKey(id) || _drained.Contains(id)) return;
                tail = new Tail { Path = path };
                _tails[id] = tail;
            }
            tail.Timer = new Timer(_ => Read(id, tail, drain: false), null, 0, PollMs);
        }

        /// <summary>Final read (what the task wrote right before exiting), then stop following.</summary>
        public void Finish(string id, string path = null)
        {
            Tail tail;
            lock (_gate)
            {
                if (_drained.Contains(id)) return;
                if (!_tails.TryGetValue(id, out tail))
                {
                    // Never followed (the launch result came in a shape we did not parse): show
                    // the file once anyway, so a finished task still has its output in the card.
                    if (path == null) return;
                    tail = new Tail { Path = path };
                }
                _tails.Remove(id);
                _drained.Add(id);
            }
            tail.Timer?.Dispose();
            Read(id, tail, drain: true);
        }

        public void StopAll()
        {
            List<Tail> tails;
            lock (_gate)
            {
                tails = new List<Tail>(_tails.Values);
                _tails.Clear();
                _drained.Clear();
            }
            foreach (var tail in tails) tail.Timer?.Dispose();
        }

        public void Dispose() => StopAll();

        private void Read(string id, Tail tail, bool drain)
        {
            // A poll tick is skipped while another read runs; the final drain waits for it.
            if (drain) Monitor.Enter(tail.Gate);
            else if (!Monitor.TryEnter(tail.Gate)) return;
            try
            {
                var info = new FileInfo(tail.Path);
                if (!info.Exists) return; // not created yet
                var size = info.Length;
                if (size < tail.Offset) tail.Offset = 0; // truncated / rewritten
                if (tail.First && size - tail.Offset > FirstReadMax) tail.Offset = size - FirstReadMax;
                tail.First = false;

                var sb = new StringBuilder();
                using (var fs = new FileStream(tail.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    while (size > tail.Offset)
                    {
                        var len = (int)Math.Min(size - tail.Offset, TickReadMax);
                        var buf = new byte[len];
                        fs.Seek(tail.Offset, SeekOrigin.Begin);
                        var n = fs.Read(buf, 0, len);
                        if (n <= 0) break;
                        tail.Offset += n;
                        var chars = new char[tail.Decoder.GetCharCount(buf, 0, n, flush: false)];
                        tail.Decoder.GetChars(buf, 0, n, chars, 0, flush: false);
                        sb.Append(chars);
                        if (!drain) break;
                    }
                }
                if (drain)
                {
                    var rest = new char[tail.Decoder.GetCharCount(new byte[0], 0, 0, flush: true)];
                    tail.Decoder.GetChars(new byte[0], 0, 0, rest, 0, flush: true);
                    sb.Append(rest);
                }
                if (sb.Length > 0) _onChunk(id, sb.ToString());
            }
            catch (IOException)
            {
                // The file belongs to the engine; any race (deleted, locked) just means "nothing new".
            }
            catch (UnauthorizedAccessException)
            {
            }
            finally
            {
                Monitor.Exit(tail.Gate);
            }
        }
    }
}
