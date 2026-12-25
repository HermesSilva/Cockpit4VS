using System;
using System.Diagnostics;
using System.IO;

namespace Tootega.Cockpit.Host
{
    internal static class InstructionMigration
    {
        private static FileAttributes? Attributes(string path)
        {
            try { return File.GetAttributes(path); }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
        }

        internal static string Inspect(string root)
        {
            if (string.IsNullOrEmpty(root)) return null;
            try
            {
                var file = Attributes(Path.Combine(root, "CLAUDE.md"));
                if (!file.HasValue) return null;
                const FileAttributes kind = FileAttributes.Directory | FileAttributes.ReparsePoint;
                if ((file.Value & kind) != 0 || root.StartsWith(@"\\", StringComparison.Ordinal) ||
                    Attributes(Path.Combine(root, "AGENTS.md")).HasValue) return "blocked";
                foreach (var dir in new[] { ".agents", ".claude", @".claude\skills" })
                {
                    var attr = Attributes(Path.Combine(root, dir));
                    if (attr.HasValue && (attr.Value & kind) != FileAttributes.Directory) return "blocked";
                }
                return Attributes(Path.Combine(root, @".agents\skills")).HasValue ? "blocked" : "offer";
            }
            catch (Exception) { return "blocked"; }
        }

        internal static string Apply(string root)
        {
            if (Inspect(root) != "offer") return "blocked";
            try
            {
                Directory.CreateDirectory(Path.Combine(root, @".claude\skills"));
                Directory.CreateDirectory(Path.Combine(root, ".agents"));
                // Only constant arguments reach cmd. /D disables AutoRun. Junctions
                // work without Developer Mode or an elevated Visual Studio.
                var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"),
                    @"/d /c mklink /J .agents\skills .claude\skills")
                {
                    WorkingDirectory = root,
                    CreateNoWindow = true,
                    UseShellExecute = false
                };
                using (var process = Process.Start(start))
                {
                    if (process == null) return "failed";
                    process.WaitForExit();
                    if (process.ExitCode != 0) return "failed";
                }
                try
                {
                    File.Move(Path.Combine(root, "CLAUDE.md"), Path.Combine(root, "AGENTS.md"));
                }
                catch
                {
                    Directory.Delete(Path.Combine(root, @".agents\skills"), false);
                    throw;
                }
                return "done";
            }
            catch (Exception) { return "failed"; }
        }
    }
}
