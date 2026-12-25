using System;
using System.IO;
using Tootega.Cockpit.Host;
using Xunit;

namespace Tootega.Cockpit.Tests
{
    public sealed class InstructionMigrationTests : IDisposable
    {
        private readonly string _root = Directory.CreateDirectory(Path.Combine(
            Path.GetTempPath(), "Cockpit & skills " + Guid.NewGuid())).FullName;

        public void Dispose()
        {
            // Remove the junction itself before .NET Framework's recursive cleanup.
            var link = Path.Combine(_root, @".agents\skills");
            if (Directory.Exists(link)) Directory.Delete(link, false);
            Directory.Delete(_root, true);
        }

        [Fact]
        public void OffersWithoutWritingThenSharesExistingSkills()
        {
            Assert.Null(InstructionMigration.Inspect(_root));
            var source = Path.Combine(_root, "claude.md");
            File.WriteAllText(source, "keep");
            Assert.Equal("offer", InstructionMigration.Inspect(_root));
            Assert.Single(Directory.GetFileSystemEntries(_root));
            Directory.CreateDirectory(Path.Combine(_root, @".claude\skills"));
            Assert.Equal("done", InstructionMigration.Apply(_root));
            Assert.False(File.Exists(source));
            Assert.Equal("keep", File.ReadAllText(Path.Combine(_root, "AGENTS.md")));
            File.WriteAllText(Path.Combine(_root, @".claude\skills\example"), "live");
            Assert.Equal("live", File.ReadAllText(Path.Combine(_root, @".agents\skills\example")));
            Assert.Null(InstructionMigration.Inspect(_root));
        }

        [Theory]
        [InlineData("AGENTS.md")]
        [InlineData(@".agents\skills")]
        [InlineData(".claude")]
        public void RechecksDestinationBeforeWriting(string target)
        {
            var source = Path.Combine(_root, "CLAUDE.md");
            File.WriteAllText(source, "keep");
            Assert.Equal("offer", InstructionMigration.Inspect(_root));
            var path = Path.Combine(_root, target);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, "existing");
            Assert.Equal("blocked", InstructionMigration.Apply(_root));
            Assert.Equal("keep", File.ReadAllText(source));
            Assert.Equal("existing", File.ReadAllText(path));
        }
    }
}
