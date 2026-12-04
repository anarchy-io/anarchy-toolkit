using Anarchy.Toolkit.Automation.Core.Entity;

namespace Anarchy.Toolkit.Automation.Core.Template;

/// <summary>Renders a DI validation test for a scaffolded web application.</summary>
public static class DependencyInjectionTestTemplates
{
    /// <summary>
    /// Returns the test file relative to the test project directory, or no files for a job. The generated test
    /// explicitly opts into strict validation; it does not change the application's host defaults.
    /// </summary>
    /// <param name="layout">The application layout.</param>
    /// <param name="app">The scaffolded application.</param>
    /// <param name="solutionNamespace">The solution's resolved namespace.</param>
    /// <param name="testDirectory">The solution-relative test project directory, including any test-kind alias.</param>
    /// <returns>The test file keyed by its path relative to the test project directory.</returns>
    public static IReadOnlyDictionary<string, string> Render(SolutionLayout layout, ApplicationSpec app,
        string solutionNamespace, string testDirectory)
    {
        if (!app.IsWebHost)
        {
            return new Dictionary<string, string>();
        }

        var projectName = layout.ProjectName(app);
        var folder = projectName.Replace('.', '/');
        var context = new ApplicationContext(app, projectName, layout.RootNamespace(app, solutionNamespace), null, null, null)
        {
            LayeringMode = layout.Mode
        };
        return new Dictionary<string, string>
        {
            [$"{folder}/EntryPointDependencyInjectionTest.cs"] = TemplateFiles.Render("Tests/DependencyInjectionTest.cs", new Dictionary<string, string>
            {
                ["TestNamespace"] = TestNamespace(solutionNamespace, $"{testDirectory}/{folder}"),
                ["StartupType"] = $"{context.Namespace}.Composition.{context.StartupName}"
            })
        };
    }

    private static string TestNamespace(string solutionNamespace, string path) => string.Join('.',
        SolutionLayout.Namespace(solutionNamespace, path).Split('.').Select(segment => {
            var identifier = string.Concat(segment.Select(character => char.IsLetterOrDigit(character) || character == '_' ? character : '_'));
            return identifier.Length > 0 && !char.IsDigit(identifier[0]) ? identifier : "_" + identifier;
        }));
}
