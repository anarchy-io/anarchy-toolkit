using Anarchy.Toolkit.Infrastructure.Persistence.Db.Core.Service.Storage.Database;
using System.Data.Common;

namespace Anarchy.Toolkit.Testing.Db.Fake;

/// <summary>
/// A generic test dialect that uses <see cref="IDbDialect"/> defaults except for its name and transient-error rule.
/// </summary>
/// <remarks>
/// It names itself <c>test</c>, treats no exception as a missing row or unique violation, and classifies
/// <see cref="InvalidOperationException"/> as transient. It is a test contract only, not a model of any real provider.
/// </remarks>
public sealed class TestDbDialect : IDbDialect
{
    /// <summary>The generic test dialect name.</summary>
    public static string Name => "test";

    /// <summary>Returns <see langword="false"/> for every exception.</summary>
    /// <param name="exception">The exception to inspect.</param>
    /// <returns>Always <see langword="false"/>.</returns>
    public static bool IsNoData(Exception exception) => false;

    /// <summary>Returns <see langword="false"/> for every exception.</summary>
    /// <param name="exception">The exception to inspect.</param>
    /// <returns>Always <see langword="false"/>.</returns>
    public static bool IsUniqueViolation(Exception exception) => false;

    /// <summary>Uses the generic interface default: only <see cref="DbException"/> is a server error.</summary>
    /// <param name="exception">The exception to inspect.</param>
    /// <returns>Whether the exception is a database exception.</returns>
    public static bool IsServerError(Exception exception) => exception is DbException;

    /// <summary>Classifies <see cref="InvalidOperationException"/> as transient for retry-policy tests.</summary>
    /// <param name="exception">The exception to inspect.</param>
    /// <returns><see langword="true"/> only for <see cref="InvalidOperationException"/>.</returns>
    public static bool IsTransient(Exception exception) => exception is InvalidOperationException;
}
