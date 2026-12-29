namespace Anarchy.Toolkit.Automation.Core.Template;

/// <summary>
/// The files of a solution's test projects: the shared, non-executable common project, the projects of each test
/// kind and the mock server host.
/// </summary>
public static class TestTemplates
{
    /// <summary>The toolkit's base test kit, which the common project always references.</summary>
    public const string TestingPackage = "Anarchy.Toolkit.Testing";

    /// <summary>The test kit for APIs and UIs.</summary>
    public const string TestingWebPackage = "Anarchy.Toolkit.Testing.Runtime.Web";

    /// <summary>The test kit for the mock server.</summary>
    public const string TestingMockServerPackage = "Anarchy.Toolkit.Testing.MockServer";

    /// <summary>The package of a mock server host.</summary>
    public const string MockServerPackage = "Anarchy.Toolkit.Runtime.Web.MockServer.Ui";

    /// <summary>The name of the mock server host project, which <c>make mock_server</c> finds by its suffix.</summary>
    public const string MockServerProject = "MockServer";

    /// <summary>
    /// The common project's files, keyed by path relative to its directory.
    /// </summary>
    /// <param name="projectName">The project name, e.g. <c>Common</c>.</param>
    /// <param name="rootNamespace">The root namespace and assembly name.</param>
    /// <param name="packages">The test kits it references, each versioned unless its version is null.</param>
    /// <returns>The file contents.</returns>
    public static IReadOnlyDictionary<string, string> Common(string projectName, string rootNamespace,
        IEnumerable<(string Id, string? Version)> packages) => Common(projectName, rootNamespace, packages, [], false);

    /// <summary>
    /// The common project's files, referencing <paramref name="projectReferences"/> (e.g. a single-app solution's
    /// application) as well as the test kits.
    /// </summary>
    /// <param name="projectName">The project name, e.g. <c>Common</c>.</param>
    /// <param name="rootNamespace">The root namespace and assembly name.</param>
    /// <param name="packages">The test kits it references, each versioned unless its version is null.</param>
    /// <param name="projectReferences">The projects it references, relative to its directory.</param>
    /// <param name="inheritBuildProperties">Whether <c>Directory.Build.props</c> sets the build properties.</param>
    /// <returns>The file contents.</returns>
    public static IReadOnlyDictionary<string, string> Common(string projectName, string rootNamespace,
        IEnumerable<(string Id, string? Version)> packages, IReadOnlyList<string> projectReferences, bool inheritBuildProperties) =>
        new Dictionary<string, string>
        {
            [$"{projectName}.csproj"] = ApplicationTemplates.ProjectFile(new ProjectSpec
            {
                InheritsBuildProperties = inheritBuildProperties,
                RootNamespace = rootNamespace,
                Properties = ["<IsPackable>false</IsPackable>", "<IsTestProject>false</IsTestProject>"],
                ProjectReferences = projectReferences,
                Packages = packages.ToArray()
            }),
            ["README.md"] = Readme("Common", projectName)
        };

    /// <summary>
    /// A test kind's project, referencing the common project.
    /// </summary>
    /// <param name="rootNamespace">The root namespace and assembly name.</param>
    /// <param name="commonReference">The common project's path relative to the test project's directory, if any.</param>
    /// <returns>The <c>.csproj</c> content.</returns>
    public static string TestProject(string rootNamespace, string? commonReference) =>
        ApplicationTemplates.Library(commonReference, rootNamespace);

    /// <summary>
    /// A test kind's project files: the project, referencing the common project and any
    /// <paramref name="otherReferences"/> (e.g. the mock server host), and its <c>README.md</c>.
    /// </summary>
    /// <param name="kind">The test kind, e.g. <c>Unit</c>, which selects the README.</param>
    /// <param name="projectName">The project name: the kind or its alias.</param>
    /// <param name="rootNamespace">The root namespace and assembly name.</param>
    /// <param name="commonReference">The common project's path relative to the test project's directory, if any.</param>
    /// <param name="otherReferences">Further projects it references, relative to its directory.</param>
    /// <param name="inheritBuildProperties">Whether <c>Directory.Build.props</c> sets the build properties.</param>
    /// <returns>The file contents, keyed by path relative to the project directory.</returns>
    public static IReadOnlyDictionary<string, string> TestProjectFiles(string kind, string projectName, string rootNamespace,
        string? commonReference, IReadOnlyList<string> otherReferences, bool inheritBuildProperties) =>
        new Dictionary<string, string>
        {
            [$"{projectName}.csproj"] = ApplicationTemplates.ProjectFile(new ProjectSpec
            {
                InheritsBuildProperties = inheritBuildProperties,
                RootNamespace = rootNamespace,
                ProjectReferences = [.. commonReference is null ? Array.Empty<string>() : [commonReference], .. otherReferences]
            }),
            ["README.md"] = Readme(kind, projectName)
        };

    /// <summary>
    /// A test kind's project files, as the overload without <paramref name="runnerPackages"/>, marked as a test project
    /// and referencing the test runner itself: the build only runs projects that do.
    /// </summary>
    /// <param name="kind">The test kind, e.g. <c>Unit</c>, which selects the README.</param>
    /// <param name="projectName">The project name: the kind or its alias.</param>
    /// <param name="rootNamespace">The root namespace and assembly name.</param>
    /// <param name="commonReference">The common project's path relative to the test project's directory, if any.</param>
    /// <param name="otherReferences">Further projects it references, relative to its directory.</param>
    /// <param name="inheritBuildProperties">Whether <c>Directory.Build.props</c> sets the build properties.</param>
    /// <param name="runnerPackages">The test runner's packages, each versioned unless its version is null; none when the project inherits them.</param>
    /// <param name="testingPlatform">
    /// Whether the project, through these packages or inherited ones, runs on Microsoft.Testing.Platform. It is then an
    /// executable, and test targets pass while it has no tests.
    /// </param>
    /// <returns>The file contents, keyed by path relative to the project directory.</returns>
    public static IReadOnlyDictionary<string, string> TestProjectFiles(string kind, string projectName, string rootNamespace,
        string? commonReference, IReadOnlyList<string> otherReferences, bool inheritBuildProperties,
        IReadOnlyList<(string Id, string? Version)> runnerPackages, bool testingPlatform) => new Dictionary<string, string>
        {
            [$"{projectName}.csproj"] = ApplicationTemplates.ProjectFile(new ProjectSpec
            {
                InheritsBuildProperties = inheritBuildProperties,
                Exe = testingPlatform,
                RootNamespace = rootNamespace,
                Properties = ["<IsTestProject>true</IsTestProject>", "<IsPackable>false</IsPackable>"],
                ProjectReferences = [.. commonReference is null ? Array.Empty<string>() : [commonReference], .. otherReferences],
                Packages = runnerPackages,
                Targets = testingPlatform ? AllowNoTestsTarget : ""
            }),
            ["README.md"] = Readme(kind, projectName)
        };

    // Hooked to the test target, not set as a property of the project: 'dotnet run' would also pass it to xUnit's own
    // runner, which rejects it. Inside a target, the assignment also adds to arguments the build passes as a global property.
    private const string AllowNoTestsTarget = """

          <!-- Test targets pass while there are no tests (exit code 8). Remove this once there are, so that finding none fails. -->
          <Target Name="AllowNoTests" BeforeTargets="InvokeTestingPlatform">
            <PropertyGroup>
              <TestingPlatformCommandLineArguments>$(TestingPlatformCommandLineArguments) --ignore-exit-code 8</TestingPlatformCommandLineArguments>
            </PropertyGroup>
          </Target>

        """;

    private static string Readme(string kind, string projectName) =>
        TemplateFiles.Render($"Readme/Tests/{kind}.md", new Dictionary<string, string> { ["ProjectName"] = projectName });

    /// <summary>
    /// The mock server host's files, keyed by path relative to its directory.
    /// </summary>
    /// <param name="rootNamespace">The root namespace and assembly name.</param>
    /// <param name="version">The version of <see cref="MockServerPackage"/>, or <see langword="null"/> under central package management.</param>
    /// <returns>The file contents.</returns>
    public static IReadOnlyDictionary<string, string> MockServer(string rootNamespace, string? version) => MockServer(rootNamespace, version, false);

    /// <summary>The mock server host's files, keyed by path relative to its directory.</summary>
    /// <param name="rootNamespace">The root namespace and assembly name.</param>
    /// <param name="version">The version of <see cref="MockServerPackage"/>, or <see langword="null"/> under central package management.</param>
    /// <param name="inheritBuildProperties">Whether <c>Directory.Build.props</c> sets the build properties.</param>
    /// <returns>The file contents.</returns>
    public static IReadOnlyDictionary<string, string> MockServer(string rootNamespace, string? version, bool inheritBuildProperties) =>
        new Dictionary<string, string>
        {
            [$"{MockServerProject}.csproj"] = ApplicationTemplates.ProjectFile(new ProjectSpec
            {
                Sdk = "Microsoft.NET.Sdk.Web",
                InheritsBuildProperties = inheritBuildProperties,
                Exe = true,
                RootNamespace = rootNamespace,
                Properties = inheritBuildProperties ? [] : ["<IsPackable>false</IsPackable>"],
                ItemGroups = [("Mock expectations, copied next to the assembly so they are found wherever it runs from", ["<None Include=\"mocks\\**\\*.json\" CopyToOutputDirectory=\"PreserveNewest\" />"])],
                Packages = [(MockServerPackage, version)]
            }),
            ["EntryPointLocal.cs"] = TemplateFiles.Render("Tests/MockServer/EntryPointLocal.cs", new Dictionary<string, string> { ["Namespace"] = rootNamespace }),
            ["mocks/ping.json"] = TemplateFiles.Render("Tests/MockServer/ping.json"),
            ["README.md"] = Readme(MockServerProject, MockServerProject)
        };
}
