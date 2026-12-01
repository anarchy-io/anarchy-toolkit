using Anarchy.Toolkit.Core.Health.Entity.Attribute;
using System.Reflection;
using System.Runtime.Versioning;

namespace Anarchy.Toolkit.Core.Health.Service.Health;

/// <summary>
/// <see cref="IBuildMetadata"/> read from an assembly's name, version, <see cref="TargetFrameworkAttribute"/> and
/// <see cref="ApplicationRunbookUriAttribute"/> only; the CI fields (build number, machine, user, time, commit) are
/// <see langword="null"/>.
/// </summary>
/// <remarks>
/// The fallback behind the web hosts' <c>/health/status</c> endpoint when the application registers no
/// <see cref="IBuildMetadata"/>. Workers use <c>BuildMetadataFromEmbeddedResource</c>, which also reads the
/// embedded <c>build.meta.json</c>.
/// </remarks>
/// <param name="assembly">The application's assembly.</param>
public sealed class AssemblyBuildMetadata(Assembly assembly) : IBuildMetadata
{
    private readonly Assembly _assembly = assembly ?? throw new ArgumentNullException(nameof(assembly));

    /// <inheritdoc />
    public string ApplicationName => _assembly.GetName().Name ?? "unknown";

    /// <inheritdoc />
    public string ApplicationVersion => _assembly.GetName().Version?.ToString() ?? "unknown";

    /// <inheritdoc />
    public string? TargetFramework => _assembly.GetCustomAttribute<TargetFrameworkAttribute>()?.FrameworkName;

    /// <inheritdoc />
    public string? BuildNumber => null;

    /// <inheritdoc />
    public string? BuildMachineName => null;

    /// <inheritdoc />
    public string? BuildUsername => null;

    /// <inheritdoc />
    public DateTimeOffset? BuildTimestamp => null;

    /// <inheritdoc />
    public string? BuildCommitHash => null;

    /// <inheritdoc />
    public string? RunbookUri => _assembly.GetCustomAttribute<ApplicationRunbookUriAttribute>()?.Uri;
}
