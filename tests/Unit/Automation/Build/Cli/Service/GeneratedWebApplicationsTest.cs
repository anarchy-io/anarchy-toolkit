using Anarchy.Toolkit.Automation.Build.Cli.Service;
using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Service;
using Anarchy.Toolkit.Automation.Core.Template;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Build.Cli.Service;

public class GeneratedWebApplicationsTest
{
    [Theory]
    [InlineData(LayeringMode.Folder, false)]
    [InlineData(LayeringMode.Folder, true)]
    [InlineData(LayeringMode.Prefix, false)]
    [InlineData(LayeringMode.Prefix, true)]
    public void Find_GeneratedApplications_HandlesPhysicalAndSymlinkedSolutionPaths(LayeringMode mode, bool symlinkedRoot)
    {
        if (symlinkedRoot && OperatingSystem.IsWindows())
        {
            return;
        }

        var temporary = Directory.CreateTempSubdirectory("anarchy-generated-web-").FullName;
        try
        {
            var physicalRoot = Directory.CreateDirectory(Path.Combine(temporary, "physical")).FullName;
            var workspaceRoot = physicalRoot;
            if (symlinkedRoot)
            {
                workspaceRoot = Path.Combine(temporary, "linked");
                Directory.CreateSymbolicLink(workspaceRoot, physicalRoot);
            }

            var layout = new SolutionLayout(mode, SolutionLayout.DefaultLayers);
            var api = new ApplicationSpec(ApplicationKind.Api, "Orders");
            var ui = new ApplicationSpec(ApplicationKind.Ui, "Admin");
            var job = new ApplicationSpec(ApplicationKind.Job, "Worker");
            var unlisted = new ApplicationSpec(ApplicationKind.Api, "Unlisted");
            foreach (var app in new[] { api, ui, job, unlisted })
            {
                WriteApplication(physicalRoot, layout, app);
            }

            var solution = Path.Combine(workspaceRoot, "Shop.sln");
            WriteSolution(solution, workspaceRoot, physicalRoot, layout, [api, ui, job]);
            var workspace = new SolutionWorkspace(workspaceRoot, solution, layout, [], []) { Namespace = "Shop" };

            var actual = GeneratedWebApplications.Find(workspace);

            actual.Should().BeEquivalentTo(new[] { api, ui });
        }
        finally
        {
            Directory.Delete(temporary, recursive: true);
        }
    }

    [Fact]
    public void Find_ProjectSymlinkOutsideSolution_DoesNotDiscoverIt()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var temporary = Directory.CreateTempSubdirectory("anarchy-generated-web-escape-").FullName;
        try
        {
            var root = Directory.CreateDirectory(Path.Combine(temporary, "solution")).FullName;
            var outside = Directory.CreateDirectory(Path.Combine(temporary, "outside")).FullName;
            var layout = SolutionLayout.Default;
            var app = new ApplicationSpec(ApplicationKind.Api, "Orders");
            WriteApplication(outside, layout, app);
            var projectDirectory = Path.Combine(root, layout.ProjectDirectory(app));
            Directory.CreateDirectory(Path.GetDirectoryName(projectDirectory)!);
            Directory.CreateSymbolicLink(projectDirectory, Path.Combine(outside, layout.ProjectDirectory(app)));
            var solution = Path.Combine(root, "Shop.sln");
            WriteSolution(solution, root, outside, layout, [app]);
            var workspace = new SolutionWorkspace(root, solution, layout, [], []) { Namespace = "Shop" };

            GeneratedWebApplications.Find(workspace).Should().BeEmpty();
        }
        finally
        {
            Directory.Delete(temporary, recursive: true);
        }
    }

    private static void WriteApplication(string root, SolutionLayout layout, ApplicationSpec app)
    {
        var context = new ApplicationContext(app, layout.ProjectName(app), layout.RootNamespace(app, "Shop"), null, (5000, 5001), null)
        {
            LayeringMode = layout.Mode
        };
        var directory = Path.Combine(root, layout.ProjectDirectory(app));
        foreach (var (file, content) in ApplicationTemplates.Render(context))
        {
            var path = Path.Combine(directory, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content);
        }
    }

    private static void WriteSolution(string solution, string workspaceRoot, string projectRoot, SolutionLayout layout,
        IReadOnlyList<ApplicationSpec> applications)
    {
        var entries = applications.Select(app => {
            var project = Path.Combine(projectRoot, layout.ProjectPath(app));
            var path = Path.GetRelativePath(workspaceRoot, project).Replace('/', '\\');
            return $"Project(\"{{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}}\") = \"{layout.ProjectName(app)}\", \"{path}\", \"{{00000000-0000-0000-0000-000000000001}}\"\nEndProject\n";
        });
        File.WriteAllText(solution, string.Concat(entries));
    }
}
