namespace Anarchy.Toolkit.Testing.Automation;

/// <summary>The generated solution, handed to the run's hooks.</summary>
/// <param name="Root">The solution folder.</param>
/// <param name="BuildProject">The solution's <c>build/_build.csproj</c>.</param>
/// <param name="Hosts">The project of each scaffolded host.</param>
/// <param name="LambdaRunnerProject">The local Lambda runner project.</param>
public sealed record PresetAcceptanceContext(
    string Root,
    string BuildProject,
    IReadOnlyDictionary<AcceptanceHostKind, string> Hosts,
    string LambdaRunnerProject);
