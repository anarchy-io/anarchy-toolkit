using Anarchy.Toolkit.Automation.Core.Entity;

namespace Anarchy.Toolkit.Build;

/// <summary>
/// The toolkit's accepted exceptions to its package-name hierarchy, checked by <c>IPackageHierarchyBuild</c>.
/// </summary>
internal static class PackageHierarchy
{
    /// <summary>
    /// The same-layer references across package families that the toolkit accepts, each with its reason. An entry
    /// that no longer matches such a reference is stale and fails the check.
    /// </summary>
    public static readonly IReadOnlyList<AllowedPackageReference> AllowedReferences =
    [
        new("Core.Events", "Core.Messaging.Abstractions", "events are carried by the messaging contracts"),
        new("Core.Events", "Core.Telemetry", "event publishing and processing record telemetry"),
        new("Infrastructure.Messaging.Aws", "Infrastructure.CorrelationId", "AWS consumers open correlation scopes for inbound messages"),
        new("Infrastructure.Telemetry.Serilog", "Infrastructure.CorrelationId", "the opt-in Serilog enricher reads the correlation context"),
        new("Runtime.Web.MockServer.Ui", "Runtime.Web.Ui", "the mock server UI is hosted in the shared UI shell"),
    ];
}
