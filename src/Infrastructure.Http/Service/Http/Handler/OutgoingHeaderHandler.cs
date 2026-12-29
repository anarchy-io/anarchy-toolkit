namespace Anarchy.Toolkit.Infrastructure.Http.Service.Http.Handler;

/// <summary>Evaluates and forwards an outgoing HTTP header for each send.</summary>
/// <remarks>
/// Existing headers take precedence. Values that are null, blank or contain control characters are ignored. Any header
/// added by this handler is removed when the inner send completes, including when it fails.
/// </remarks>
public sealed class OutgoingHeaderHandler : DelegatingHandler
{
    private readonly string _name;
    private readonly Func<string?> _value;

    /// <summary>Creates a handler for a single outgoing header.</summary>
    /// <param name="name">The HTTP request header name.</param>
    /// <param name="value">The value provider, called on each send.</param>
    /// <exception cref="ArgumentNullException">The header name or value provider is null.</exception>
    /// <exception cref="ArgumentException">The header name is empty or blank.</exception>
    /// <exception cref="FormatException">The header name is not a valid HTTP token.</exception>
    /// <exception cref="InvalidOperationException">The name belongs to a header that cannot be set on requests.</exception>
    public OutgoingHeaderHandler(string name, Func<string?> value)
    {
        ValidateName(name);
        ArgumentNullException.ThrowIfNull(value);
        _name = name;
        _value = value;
    }

    /// <inheritdoc/>
    protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var added = TryAddHeader(request);
        try
        {
            return base.Send(request, cancellationToken);
        }
        finally
        {
            if (added)
            {
                request.Headers.Remove(_name);
            }
        }
    }

    /// <inheritdoc/>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
                                                                 CancellationToken cancellationToken)
    {
        var added = TryAddHeader(request);
        try
        {
            return await base.SendAsync(request, cancellationToken);
        }
        finally
        {
            if (added)
            {
                request.Headers.Remove(_name);
            }
        }
    }

    internal static void ValidateName(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        // Let HttpRequestHeaders validate the name without adding or parsing a value.
        using var request = new HttpRequestMessage();
        _ = request.Headers.Contains(name);
    }

    private bool TryAddHeader(HttpRequestMessage request)
    {
        var value = _value();
        if (string.IsNullOrWhiteSpace(value) || value.Any(char.IsControl) ||
            request.Headers.NonValidated.Contains(_name) ||
            request.Content?.Headers.NonValidated.Contains(_name) == true)
        {
            return false;
        }

        return request.Headers.TryAddWithoutValidation(_name, value);
    }
}
