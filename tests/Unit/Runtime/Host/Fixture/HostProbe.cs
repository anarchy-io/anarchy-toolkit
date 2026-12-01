using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration;
using Anarchy.Toolkit.Runtime.Host;

namespace Anarchy.Toolkit.Tests.Unit.Runtime.Host.Fixture;

/// <summary>What a test startup saw when its <c>ConfigureServices</c> ran.</summary>
public sealed record HostProbe(HostKind? Kind, bool IsLocal)
{
    public const string QaEnvironment = "QA";

    public static AppEnvironmentOptions LocalOptions(string environmentName)
    {
        var options = new AppEnvironmentOptions();
        options.LocalEnvironments.Add(environmentName);
        return options;
    }
}
