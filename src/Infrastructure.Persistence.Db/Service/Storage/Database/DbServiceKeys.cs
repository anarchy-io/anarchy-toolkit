namespace Anarchy.Toolkit.Infrastructure.Persistence.Db.Service.Storage.Database;

/// <summary>
///     Service keys under which the provider modules register their connection pools and storage policies.
/// </summary>
/// <remarks>
///     The values match the descriptions of
///     <see cref="Anarchy.Toolkit.Core.Persistence.Abstractions.ValueSet.Storage.Database.DataStorageInstanceType" />.
///     Pools and policies are typed by connection (for example <c>IStoragePolicy&lt;NpgsqlConnection&gt;</c>), so
///     several providers can use the same keys side by side.
/// </remarks>
public static class DbServiceKeys
{
    /// <summary>Key of the writer (primary) connection pool and storage policy: <c>writer</c>.</summary>
    public const string Writer = "writer";

    /// <summary>Key of the reader (read-only replica) connection pool and storage policy: <c>reader</c>.</summary>
    public const string Reader = "reader";
}
