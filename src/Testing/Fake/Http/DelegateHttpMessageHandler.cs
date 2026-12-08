namespace Anarchy.Toolkit.Testing.Fake.Http;

/// <summary>
/// An <see cref="HttpMessageHandler"/> that delegates requests and cancellation tokens to caller-supplied callbacks.
/// </summary>
/// <remarks>
/// Use this handler for tests of HTTP clients and repositories. It does not perform network I/O; the callback supplies
/// the response and the test caller disposes it according to the normal <see cref="HttpClient"/> rules.
/// </remarks>
public sealed class DelegateHttpMessageHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>? _sendAsync;
    private readonly Func<HttpRequestMessage, CancellationToken, HttpResponseMessage>? _send;

    /// <summary>
    /// Creates a handler that invokes <paramref name="sendAsync"/> for every asynchronous request.
    /// </summary>
    /// <param name="sendAsync">The request callback, which may capture the request, return a response, throw or observe cancellation.</param>
    /// <exception cref="ArgumentNullException"><paramref name="sendAsync"/> is <see langword="null"/>.</exception>
    public DelegateHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> sendAsync)
    {
        ArgumentNullException.ThrowIfNull(sendAsync);
        _sendAsync = sendAsync;
    }

    /// <summary>
    /// Creates a handler backed by a synchronous request callback, for clients that use <see cref="HttpMessageHandler.Send(HttpRequestMessage, CancellationToken)"/>.
    /// </summary>
    /// <param name="send">The request callback, which may capture the request, return a response or throw.</param>
    /// <returns>A handler that invokes <paramref name="send"/> for synchronous and asynchronous requests.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="send"/> is <see langword="null"/>.</exception>
    public static DelegateHttpMessageHandler FromSynchronous(Func<HttpRequestMessage, CancellationToken, HttpResponseMessage> send)
    {
        ArgumentNullException.ThrowIfNull(send);
        return new DelegateHttpMessageHandler(send);
    }

    private DelegateHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, HttpResponseMessage> send) => _send = send;

    /// <inheritdoc/>
    protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken) =>
        _send?.Invoke(request, cancellationToken) ?? throw new NotSupportedException("This handler has no synchronous callback.");

    /// <inheritdoc/>
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        _sendAsync is not null
            ? _sendAsync(request, cancellationToken)
            : Task.FromResult(_send!(request, cancellationToken));
}
