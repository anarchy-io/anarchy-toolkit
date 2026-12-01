namespace Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration;

/// <summary>
/// The environment names considered local. Names are compared without regard to case.
/// </summary>
public class AppEnvironmentOptions
{
    /// <summary>
    /// Local names, initially Development and Local. All other names are remote.
    /// </summary>
    /// <remarks>
    /// <see cref="AppEnvironments.Development"/> is always local, even when removed from this collection, so
    /// <c>IsLocal()</c> is never false while <c>IsDevelopment()</c> is true. Null or blank names are rejected.
    /// </remarks>
    public ICollection<string> LocalEnvironments { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
        AppEnvironments.Development,
        AppEnvironments.Local
    };
}
