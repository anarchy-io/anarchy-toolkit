using Anarchy.Toolkit.Core.Persistence.Abstractions.ValueSet.Storage.Database;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Entity.Configuration.Storage.Database;
using System.Data.Common;

namespace Anarchy.Toolkit.Infrastructure.Persistence.Db.Oracle.Entity.Configuration.Storage.Database;

/// <summary>
///     Builds an Oracle (ODP.NET) connection string from <see cref="OracleConnectionOptions" />, selecting the
///     reader or writer host based on the requested <see cref="DataStorageInstanceType" />.
/// </summary>
/// <remarks>
///     ODP.NET has no connection string keys for the command timeout or session time zone; they are exposed through
///     <see cref="CommandTimeout" /> and <see cref="SessionTimeZone" /> and applied by the connection pool.
///     <para>
///     The data source is a full connect descriptor with <c>EXPIRE_TIME</c> (TCP keepalive probes to detect
///     half-open connections, default 1 minute) and <c>CONNECT_TIMEOUT</c> (default 10 seconds). Pooling is enabled
///     with the option pool sizes (default 1 to 100) and connection lifetime (default 300 seconds).
///     </para>
/// </remarks>
/// <param name="options">The Oracle connection options.</param>
public class OracleConnectionString(OracleConnectionOptions options)
    : DbConnectionStringBase<OracleConnectionOptions>(options)
{
    /// <summary>Listener port used when <c>Port</c> is not set: 1521.</summary>
    public const uint DefaultPort = 1521;

    /// <inheritdoc/>
    protected override string ConfigError => "Invalid Oracle connection settings";

    /// <summary>Command timeout (seconds) to set on every connection; the configured value, with a minimum of 1.</summary>
    public int CommandTimeout => Math.Max(1, Options.CommandTimeout);

    /// <summary>Session time zone to set on every connection, or <c>null</c> to keep the client default.</summary>
    public string? SessionTimeZone => string.IsNullOrWhiteSpace(Options.TimeZone) ? null : Options.TimeZone;

    /// <inheritdoc/>
    protected override IEnumerable<KeyValuePair<string, object>> ConnectionSettings(Uri host)
    {
        var hostName = host.IsAbsoluteUri ? host.Host : host.OriginalString;

        return new Dictionary<string, object> {
            { "User Id", Escape(Options.Username) },
            { "Password", Escape(Options.Password) },
            // Full connect descriptor rather than EZConnect so the client-side EXPIRE_TIME (minutes) can be set: it
            // sends TCP keepalive probes, detecting half-open connections (common after an AWS Lambda freeze/thaw)
            // instead of blocking on a dead socket until the OS TCP retransmit timeout elapses.
            {
                "Data Source",
                Escape($"(DESCRIPTION=(EXPIRE_TIME={Options.ExpireTime})(CONNECT_TIMEOUT={Options.ConnectionTimeout})"
                + $"(ADDRESS=(PROTOCOL=TCP)(HOST={hostName})(PORT={Options.Port ?? DefaultPort}))"
                + $"(CONNECT_DATA=(SERVICE_NAME={Options.DbName})))")
            },
            // Bound how long establishing a physical connection may block so a dead endpoint fails fast
            // instead of stalling the whole request.
            { "Connection Timeout", Options.ConnectionTimeout },
            { "Pooling", true },
            { "Min Pool Size", Options.MinimumPoolSize },
            { "Max Pool Size", Options.MaximumPoolSize },
            // Retire pooled physical connections after a bounded lifetime so the pool does not hold stale sessions.
            { "Connection Lifetime", Options.ConnectionLifetime }
        };
    }

    private static string Escape(string value)
    {
        if (value.StartsWith('='))
        {
            return $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
        }

        // Keep ordinary descriptors verbatim: their internal '=' signs need no quoting.
        if (value.AsSpan().IndexOfAny(';', '\'', '"') < 0 && value.Trim() == value && !value.Any(char.IsControl))
        {
            return value;
        }

        var builder = new DbConnectionStringBuilder { ["value"] = value };
        return builder.ConnectionString["value=".Length..];
    }
}
