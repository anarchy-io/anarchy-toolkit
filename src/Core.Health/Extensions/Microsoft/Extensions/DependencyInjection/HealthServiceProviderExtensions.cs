using Anarchy.Toolkit.Core.Health.Checks;
using Microsoft.Extensions.DependencyInjection;

namespace Anarchy.Toolkit.Core.Health.Extensions.Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Resolves the registered health checks the way every toolkit runner does.
/// </summary>
public static class HealthServiceProviderExtensions
{
    /// <param name="provider">The request's scoped service provider.</param>
    extension(IServiceProvider provider)
    {
        /// <summary>
        /// Every <see cref="IHealthCheck"/> service, followed by the checks of a legacy
        /// <c>IReadOnlyCollection&lt;IHealthCheck&gt;</c> registration (the last one registered) when there is one;
        /// an instance appearing in both is run once.
        /// </summary>
        /// <remarks>
        /// The <c>IReadOnlyCollection&lt;IHealthCheck&gt;</c> registration is the pre-<c>IEnumerable</c> contract,
        /// still read during the migration; register checks with <c>AddHealthCheck&lt;T&gt;()</c> instead.
        /// </remarks>
        /// <returns>The checks to run.</returns>
        public IReadOnlyCollection<IHealthCheck> GetHealthChecks()
        {
            ArgumentNullException.ThrowIfNull(provider);

            var checks = provider.GetServices<IHealthCheck>();
            var legacy = provider.GetService<IReadOnlyCollection<IHealthCheck>>() ?? [];

            return checks.Concat(legacy).Distinct<IHealthCheck>(ReferenceEqualityComparer.Instance).ToArray();
        }
    }
}
