using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using Microsoft.VisualStudio.Threading;
using Tootega.Cockpit.Session;
using Tootega.Cockpit.Util;

namespace Tootega.Cockpit.Host
{
    /// <summary>
    /// Background commands (run_in_background) shown where a Visual Studio developer expects
    /// process output: the Output window, in a "Cockpit: Background" pane. It is fed with what the
    /// engine writes to each task's .output file (see Session/BgOutputTail.cs). Nothing here runs
    /// the process — the CLI owns it; this only shows what it is doing.
    ///
    /// The VS Code base opens one terminal per task (src/panel/BgTerminals.ts). Visual Studio has
    /// no scriptable terminal, so this is the idiomatic substitute: one pane, a header whenever
    /// the writing task changes, and the output cleaned of what a pane cannot render (ANSI colour
    /// codes, carriage-return redraws).
    ///
    /// Threading: chunks arrive from timer threads. Writes use OutputStringThreadSafe; creating
    /// and revealing the pane hops to the UI thread through the JoinableTaskFactory.
    /// </summary>
    internal sealed class BgOutputPane : IBgOutputSink
    {
        private static readonly Guid PaneGuid = new Guid("8b1e6f3a-4c2d-4e9b-a7f5-1d3c6b9e2a74");
        /// <summary>StandardToolWindows.Output.</summary>
        private static readonly Guid OutputWindowGuid = new Guid("34E76E81-EE4A-11D0-AE2E-00A0C90FFFC3");
        private static readonly Regex Ansi = new Regex(@"\x1b\[[0-9;?]*[ -/]*[@-~]", RegexOptions.Compiled);

        private readonly object _gate = new object();
        private readonly Dictionary<string, string> _titles = new Dictionary<string, string>(StringComparer.Ordinal);
        /// <summary>Text written before the pane existed (it is created on the UI thread).</summary>
        private readonly StringBuilder _pending = new StringBuilder();
        private IVsOutputWindowPane _pane;
        private string _lastWriter;
        private bool _lineOpen;

        public void Begin(string id, string tool, string label, string command)
        {
            lock (_gate)
            {
                _titles[id] = tool + " · " + label;
                AppendLocked(id, command != null ? "$ " + command + "\n" : string.Empty, forceHeader: true);
            }
            Reveal();
        }

        public void Write(string id, string chunk)
        {
            lock (_gate) AppendLocked(id, Clean(chunk), forceHeader: false);
        }

        public void End(string id, string status, int? exitCode)
        {
            var failed = status == "failed" || (exitCode.HasValue && exitCode.Value != 0);
            var stopped = status == "killed" || status == "stopped";
            var line = failed
                ? "✕ Failed" + (exitCode.HasValue ? " · exit " + exitCode.Value : string.Empty)
                : stopped ? "■ Stopped" : "✓ Done";
            lock (_gate)
            {
                AppendLocked(id, line + "\n", forceHeader: false);
                _titles.Remove(id);
            }
        }

        /// <summary>
        /// The output as a terminal would leave it: ANSI codes dropped, CR LF normalised, and a
        /// carriage return without a newline (progress bars) keeps only what was drawn last.
        /// </summary>
        internal static string Clean(string text)
        {
            var lines = Ansi.Replace(text, string.Empty).Replace("\r\n", "\n").Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                var cr = lines[i].LastIndexOf('\r');
                if (cr >= 0) lines[i] = lines[i].Substring(cr + 1);
            }
            return string.Join("\n", lines);
        }

        private void AppendLocked(string id, string text, bool forceHeader)
        {
            var sb = new StringBuilder();
            if (forceHeader || _lastWriter != id)
            {
                if (_lineOpen) sb.Append('\n');
                _titles.TryGetValue(id, out var title);
                sb.Append("── ").Append(title ?? id).Append(" ──\n");
                _lastWriter = id;
                _lineOpen = false;
            }
            sb.Append(text);
            if (sb.Length == 0) return;
            _lineOpen = sb[sb.Length - 1] != '\n';

            var output = sb.ToString().Replace("\n", Environment.NewLine);
            if (_pane == null) _pending.Append(output);
            else WriteToPane(output);
        }

        private void WriteToPane(string text)
        {
            try
            {
                // Thread-safe by contract: chunks come from the tail's timer threads.
#pragma warning disable VSTHRD010
                _pane.OutputStringThreadSafe(text);
#pragma warning restore VSTHRD010
            }
            catch (Exception ex)
            {
                Log.Debug("background pane: write failed: " + ex.Message);
            }
        }

        /// <summary>Creates the pane if needed, selects it and shows the Output window without stealing focus.</summary>
        private void Reveal()
        {
            // VSSDK007: FileAndForget is the sanctioned way to neither await nor join — the caller
            // is the CLI reader thread, which must not block on the UI thread.
#pragma warning disable VSSDK007
            ThreadHelper.JoinableTaskFactory.RunAsync(async delegate
            {
                await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
                try
                {
                    if (_pane == null)
                    {
                        if (!(Package.GetGlobalService(typeof(SVsOutputWindow)) is IVsOutputWindow output)) return;
                        var guid = PaneGuid;
                        output.CreatePane(ref guid, "Cockpit: Background", 1, 1);
                        output.GetPane(ref guid, out var pane);
                        lock (_gate)
                        {
                            _pane = pane;
                            if (_pane != null && _pending.Length > 0)
                            {
                                WriteToPane(_pending.ToString());
                                _pending.Clear();
                            }
                        }
                    }
                    if (_pane == null) return;
                    _pane.Activate();

                    if (Package.GetGlobalService(typeof(SVsUIShell)) is IVsUIShell shell)
                    {
                        var window = OutputWindowGuid;
                        if (ErrorHandler.Succeeded(shell.FindToolWindow((uint)__VSFINDTOOLWIN.FTW_fForceCreate, ref window, out var frame)))
                            frame?.ShowNoActivate();
                    }
                }
                catch (Exception ex)
                {
                    Log.Error("background pane: reveal failed", ex);
                }
            }).FileAndForget("tootega/cockpit/bgOutputPane");
#pragma warning restore VSSDK007
        }
    }
}
