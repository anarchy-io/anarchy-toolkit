using Anarchy.Toolkit.Infrastructure.CorrelationId.Core.Entity;
using Microsoft.Extensions.Logging;

namespace Anarchy.Toolkit.Infrastructure.CorrelationId.Core.Service;

public static partial class CorrelationContext
{
    /// <summary>
    /// Opens a correlation scope from message attributes, for message consumers and custom message pipelines.
    /// </summary>
    /// <remarks>
    /// Each identifier is read from <see cref="CorrelationIdOptions.CorrelationIdAttributeName"/> (or
    /// <see cref="CorrelationIdOptions.AttemptIdAttributeName"/>) and then from its aliases, in order; the first
    /// non-empty value wins. A missing identifier falls back to the current context's value, then to a new GUID; it
    /// never throws. The logging scope and activity tags use the options' log property names.
    /// </remarks>
    /// <param name="logger">The logger whose provider receives the structured scope.</param>
    /// <param name="attributes">The message attributes.</param>
    /// <param name="options">The attribute and log property names.</param>
    /// <returns>A scope that restores the prior correlation context when disposed.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <example>
    /// <code language="csharp">
    /// using (CorrelationContext.BeginScopeFromAttributes(logger, message.Attributes, correlationOptions))
    ///     await handler.HandleAsync(message, cancellationToken);
    /// </code>
    /// </example>
    public static IDisposable BeginScopeFromAttributes(ILogger logger, IReadOnlyDictionary<string, string> attributes,
                                                       CorrelationIdOptions options)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(attributes);
        ArgumentNullException.ThrowIfNull(options);

        var correlationId = ReadAttribute(attributes, options.CorrelationIdAttributeName,
                                options.CorrelationIdAttributeAliases)
            ?? CorrelationId
            ?? Guid.NewGuid().ToString();
        var attemptId = ReadAttribute(attributes, options.AttemptIdAttributeName, options.AttemptIdAttributeAliases)
            ?? AttemptId
            ?? Guid.NewGuid().ToString();

        return BeginScope(logger, correlationId, attemptId, options.CorrelationIdPropertyName,
            options.AttemptIdPropertyName);
    }

    private static string? ReadAttribute(IReadOnlyDictionary<string, string> attributes, string? name,
                                         IReadOnlyList<string>? aliases)
    {
        if (TryRead(attributes, name, out var value))
        {
            return value;
        }

        if (aliases is null)
        {
            return null;
        }

        foreach (var alias in aliases)
        {
            if (TryRead(attributes, alias, out value))
            {
                return value;
            }
        }

        return null;
    }

    private static bool TryRead(IReadOnlyDictionary<string, string> attributes, string? name, out string? value)
    {
        value = null;
        if (string.IsNullOrEmpty(name) || !attributes.TryGetValue(name, out var found) || string.IsNullOrEmpty(found))
        {
            return false;
        }

        value = found;
        return true;
    }
}
