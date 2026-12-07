using Anarchy.Toolkit.Automation.Build.Cli.Service.SelfUpdate.Exceptions;
using NuGet.Common;
using NuGet.Configuration;
using NuGet.Protocol;
using NuGet.Protocol.Core.Types;
using NuGet.Versioning;

namespace Anarchy.Toolkit.Automation.Build.Cli.Service.SelfUpdate;

/// <summary>
/// Looks the package up in every enabled NuGet source of a NuGet configuration, in parallel, and keeps the highest
/// version. Failing sources are skipped; if all of them fail, <see cref="ToolVersionLookupException"/> is thrown.
/// </summary>
/// <param name="settings">The NuGet settings whose sources are queried.</param>
public sealed class NuGetToolVersionSource(ISettings settings) : IToolVersionSource
{
    /// <inheritdoc />
    public async Task<NuGetVersion?> GetLatestVersionAsync(
        string packageId, bool includePrerelease, CancellationToken cancellationToken)
    {
        var sources = new PackageSourceProvider(settings).LoadPackageSources().Where(s => s.IsEnabled).ToList();
        if (sources.Count == 0)
        {
            throw new ToolVersionLookupException(packageId);
        }

        using var cache = new SourceCacheContext();
        var results = await Task.WhenAll(sources.Select(s => QueryAsync(s, packageId, cache, cancellationToken)));
        cancellationToken.ThrowIfCancellationRequested();
        if (results.All(r => r.Error is not null))
        {
            throw new ToolVersionLookupException(packageId, results[0].Error);
        }

        return results
            .SelectMany(r => r.Versions)
            .Where(v => includePrerelease || !v.IsPrerelease)
            .Max();
    }

    private static async Task<(IReadOnlyList<NuGetVersion> Versions, Exception? Error)> QueryAsync(
        PackageSource source, string packageId, SourceCacheContext cache, CancellationToken cancellationToken)
    {
        try
        {
            var repository = Repository.Factory.GetCoreV3(source);
            var resource = await repository.GetResourceAsync<FindPackageByIdResource>(cancellationToken)
                           ?? throw new InvalidOperationException($"{source.Source} is not a NuGet feed.");
            var versions = await resource.GetAllVersionsAsync(packageId, cache, NullLogger.Instance, cancellationToken);
            return ((versions ?? []).ToList(), null);
        }
        catch (Exception exception)
        {
            return ([], exception);
        }
    }
}
