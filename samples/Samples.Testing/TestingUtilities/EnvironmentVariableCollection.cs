using Anarchy.Toolkit.Testing.Fake.Environment;

namespace Anarchy.Toolkit.Samples.Testing.TestingUtilities;

/// <summary>
/// Serializes sample tests that mutate process environment variables through <see cref="EnvironmentVariableContext"/>.
/// Collection definitions are declared in the test assembly so xUnit can discover them.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class EnvironmentVariableCollection
{
    public const string Name = "EnvironmentVariables";
}
