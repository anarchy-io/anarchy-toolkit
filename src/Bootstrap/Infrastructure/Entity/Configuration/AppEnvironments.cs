using Anarchy.Toolkit.Bootstrap.Extensions.Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting;
using System.Runtime.CompilerServices;

namespace Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration;

/// <summary>
/// Names of the environments supported by the toolkit, for use with <see cref="Microsoft.Extensions.Hosting.IHostEnvironment"/>
/// (e.g. through <see cref="HostEnvironmentEnvExtensions"/>).
/// </summary>
public static class AppEnvironments
{
    private static readonly AppEnvironmentPolicy Policy = new();
    private static readonly ConditionalWeakTable<IHostEnvironment, AppEnvironmentPolicy> Attached = new();

    /// <summary>
    /// Specifies the Development environment.
    /// </summary>
    /// <remarks>The development environment can enable features that shouldn't be exposed in production. Because of the performance cost, scope validation and dependency validation only happens in development.</remarks>
    public const string Development = "Development";

    /// <summary>
    /// Specifies the Local environment, which is local but is not ASP.NET Core's Development environment.
    /// </summary>
    public const string Local = "Local";

    /// <summary>
    /// Specifies the Testing environment.
    /// </summary>
    /// <remarks>The testing environment can be used to by developers validate app changes before changing the environment to acceptance.</remarks>
    public const string Testing = "Testing";

    /// <summary>
    /// Specifies the Acceptance environment.
    /// </summary>
    /// <remarks>The acceptance environment can be used to by stakeholders validate app changes before changing the environment to production.</remarks>
    public const string Acceptance = "Acceptance";

    /// <summary>
    /// Specifies the Staging environment.
    /// </summary>
    /// <remarks>The staging environment can be used to validate an application in a production-like setting before deployment to production.</remarks>
    public const string Staging = "Staging";

    /// <summary>
    /// Specifies the Production environment.
    /// </summary>
    /// <remarks>The production environment should be configured to maximize security, performance, and application robustness.</remarks>
    public const string Production = "Production";

    /// <summary>
    /// The toolkit's named environments. Custom names can also be classified by the policy.
    /// </summary>
    public static readonly IReadOnlyCollection<string> AllAvailable = [
        Development,
        Local,
        Testing,
        Acceptance,
        Staging,
        Production
    ];

    /// <summary>
    /// Configures the process-wide local environment names before the first local or remote classification.
    /// </summary>
    /// <param name="options">The local environment names to snapshot. Do not mutate them while this method is running.</param>
    /// <remarks>
    /// Equivalent sets are accepted even after classification; a different set after configuration or the first
    /// classification throws <see cref="Exceptions.AppEnvironmentsAlreadyEvaluatedException"/>. Every host in the process
    /// uses this policy unless options are attached to its environment with <see cref="Attach"/>.
    /// <see cref="Development"/> is always local, whether or not the options include it.
    /// </remarks>
    public static void Configure(AppEnvironmentOptions options)
    {
        Policy.Configure(options);
    }

    /// <summary>
    /// Attaches local environment names to one host's environment, overriding the process-wide policy for that
    /// instance only, so several hosts in one process (e.g. <c>WebApplicationFactory</c> tests) can classify differently.
    /// </summary>
    /// <param name="environment">The host environment instance the options apply to.</param>
    /// <param name="options">The local environment names to snapshot. Do not mutate them while this method is running.</param>
    /// <remarks>
    /// Attaching equivalent options again is a no-op. Different options replace the attached ones until that
    /// environment is first classified; after that they throw <see cref="Exceptions.AppEnvironmentsAlreadyEvaluatedException"/>.
    /// An environment classified before any attach used the process-wide policy, so it accepts only options equivalent
    /// to it. The same validation applies as for <see cref="Configure"/>, and <see cref="Development"/> is always local.
    /// The attachment lives as long as the environment instance.
    /// </remarks>
    public static void Attach(IHostEnvironment environment, AppEnvironmentOptions options)
    {
        ArgumentNullException.ThrowIfNull(environment);

        var snapshot = AppEnvironmentPolicy.CreateSnapshot(options);
        var policy = Attached.GetValue(environment, _ => new AppEnvironmentPolicy(snapshot));
        policy.Attach(snapshot);
    }

    internal static bool IsLocal(IHostEnvironment environment)
    {
        // An environment read without an attachment is bound to the default policy, so a later conflicting attach throws.
        return Attached.GetValue(environment, _ => Policy).IsLocal(environment.EnvironmentName);
    }
}
