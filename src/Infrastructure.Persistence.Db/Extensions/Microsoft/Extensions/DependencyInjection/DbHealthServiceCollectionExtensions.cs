using Anarchy.Toolkit.Core.Health.Checks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Anarchy.Toolkit.Infrastructure.Persistence.Db.Extensions.Microsoft.Extensions.DependencyInjection;

/// <summary>
///     Registration helpers for database-backed service health reports.
/// </summary>
public static class DbHealthServiceCollectionExtensions
{
    /// <summary>
    ///     Registers the given reader and writer health reports, each as itself and as a scoped
    ///     <see cref="IHealthCheck" /> service.
    /// </summary>
    /// <typeparam name="TReaderReport">Health report for the reader instance (for example a <c>DbHealthReportBase</c> subclass).</typeparam>
    /// <typeparam name="TWriterReport">Health report for the writer instance.</typeparam>
    /// <param name="services">The service collection to add the reports to.</param>
    /// <returns>The same service collection, for chaining.</returns>
    /// <remarks>
    ///     All registrations are scoped, and the health runners resolve them from a new scope per request. The
    ///     <see cref="IHealthCheck" /> registrations use <c>TryAddEnumerable</c>, so they add up with the
    ///     application's and other providers' checks, and calling this method twice registers each report once.
    /// </remarks>
    /// <example>
    ///     <code language="csharp">
    ///     services.AddDbHealthReports&lt;MyReaderHealthReport, MyWriterHealthReport&gt;();
    ///     </code>
    /// </example>
    public static IServiceCollection AddDbHealthReports<TReaderReport, TWriterReport>(
        this IServiceCollection services)
        where TReaderReport : class, IHealthCheck
        where TWriterReport : class, IHealthCheck
    {
        services.TryAddScoped<TReaderReport>();
        services.TryAddScoped<TWriterReport>();
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IHealthCheck, TReaderReport>(
            provider => provider.GetRequiredService<TReaderReport>()));
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IHealthCheck, TWriterReport>(
            provider => provider.GetRequiredService<TWriterReport>()));

        return services;
    }
}
