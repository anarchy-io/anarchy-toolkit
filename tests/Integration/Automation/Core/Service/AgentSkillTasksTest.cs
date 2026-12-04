using Anarchy.Toolkit.Automation.Core.Service;
using AwesomeAssertions;
using System.Diagnostics;

namespace Anarchy.Toolkit.Tests.Integration.Automation.Core.Service;

public class AgentSkillTasksTest
{
    [Fact]
    public void ReadMakeTargets_SkipsGitIgnoredFilesAndReadsUntrackedOnes()
    {
        var root = Path.Combine(Path.GetTempPath(), "agent-skills-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "local"));
        try
        {
            void Git(params string[] args)
            {
                var start = new ProcessStartInfo("git") { WorkingDirectory = root, RedirectStandardOutput = true, RedirectStandardError = true };
                foreach (var arg in args)
                {
                    start.ArgumentList.Add(arg);
                }

                using var process = Process.Start(start)!;
                process.WaitForExit();
                process.ExitCode.Should().Be(0, process.StandardError.ReadToEnd());
            }
            Git("init", "-q");
            File.WriteAllText(Path.Combine(root, ".gitignore"), "local/\n");
            File.WriteAllText(Path.Combine(root, "tracked.mk"), "tracked: #? Tracked target\n");
            File.WriteAllText(Path.Combine(root, "untracked.mk"), "untracked: #? Untracked target\n");
            File.WriteAllText(Path.Combine(root, "local", "ignored.mk"), "ignored: #? Ignored target\n");
            Git("add", ".gitignore", "tracked.mk");

            AgentSkillTasks.ReadMakeTargets(root, "test").Select(action => action.Name)
                .Should().BeEquivalentTo("tracked", "untracked");
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }
}
