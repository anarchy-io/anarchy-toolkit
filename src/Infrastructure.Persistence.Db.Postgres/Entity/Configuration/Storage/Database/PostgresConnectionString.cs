using Anarchy.Toolkit.Core.Persistence.Abstractions.ValueSet.Storage.Database;
using Anarchy.Toolkit.Infrastructure.Persistence.Db.Entity.Configuration.Storage.Database;
using System.Data.Common;

namespace Anarchy.Toolkit.Infrastructure.Persistence.Db.Postgres.Entity.Configuration.Storage.Database;

/// <summary>
///     Builds a Postgres connection string from <see cref="PostgresConnectionOptions" />, selecting the
///     reader or writer host based on the requested <see cref="DataStorageInstanceType" />.
/// </summary>
/// <remarks>
///     Pooling and TCP keepalive are always enabled. The connection timeout (default 10 seconds), pool sizes (default
///     1 to 100), keepalive (default 30 seconds), idle lifetime (default 60 seconds) and pruning interval (default 10
///     seconds) come from the options, so half-open connections (e.g. after an AWS Lambda freeze/thaw) are evicted.
///     The port defaults to 5432 and the command timeout has a minimum of 1 second.
/// </remarks>
/// <param name="options">The PostgreSQL connection options.</param>
public class PostgresConnectionString(PostgresConnectionOptions options)
    : DbConnectionStringBase<PostgresConnectionOptions>(options)
{
    /// <inheritdoc/>
    protected override string ConfigError => "Invalid Postgres connection settings";

    /// <inheritdoc/>
    protected override IEnumerable<KeyValuePair<string, object>> ConnectionSettings(Uri host)
    {
        return new Dictionary<string, object> {
            { "Host", Escape(host.ToString()) },
            { "Port", Options.Port ?? 5432 },
            { "Username", Escape(Options.Username) },
            { "Password", Escape(Options.Password) },
            { "Database", Escape(Options.DbName) },
            { "TimeZone", Escape(Options.TimeZone) },
            { "CommandTimeout", Math.Max(1, Options.CommandTimeout) },
            // Bound how long establishing a physical connection may block so a dead endpoint fails fast
            // instead of stalling the whole request.
            { "Timeout", Options.ConnectionTimeout },
            { "Pooling", true },
            { "MinPoolSize", Options.MinimumPoolSize },
            { "MaxPoolSize", Options.MaximumPoolSize },
            // Detect and evict half-open TCP connections (common after an AWS Lambda freeze/thaw) instead of
            // blocking on a dead socket until the OS TCP retransmit timeout elapses. Keepalive probes and a
            // bounded idle lifetime keep the pool populated only with live connections.
            { "Keepalive", Options.Keepalive },
            { "Tcp Keepalive", true },
            { "Connection Idle Lifetime", Options.ConnectionIdleLifetime },
            { "Connection Pruning Interval", Options.ConnectionPruningInterval }
        };
    }

    private static string Escape(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        if (value.StartsWith('='))
        {
            return $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
        }

        if (value.AsSpan().IndexOfAny(';', '\'', '"') < 0 && value.Trim() == value && !value.Any(char.IsControl))
        {
            return value;
        }

        var builder = new DbConnectionStringBuilder { ["value"] = value };
        return builder.ConnectionString["value=".Length..];
    }
}
