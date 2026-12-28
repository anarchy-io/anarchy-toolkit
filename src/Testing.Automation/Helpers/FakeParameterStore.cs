using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;

namespace Anarchy.Toolkit.Testing.Automation.Helpers;

/// <summary>
/// A local Systems Manager endpoint that answers <c>GetParametersByPath</c> with no parameters and records the
/// requested paths. Point hosts at it with <c>AWS_ENDPOINT_URL_SSM</c>.
/// </summary>
public sealed class FakeParameterStore : IDisposable
{
    private const int StartAttempts = 5;
    private readonly HttpListener _listener;
    private readonly ConcurrentQueue<string> _paths = new();

    /// <summary>Starts listening on a free local port.</summary>
    public FakeParameterStore() : this(FreePorts.Next)
    {
    }

    internal FakeParameterStore(Func<int> nextPort)
    {
        (_listener, Url) = Start(nextPort);
        _ = Task.Run(ServeAsync);
    }

    /// <summary>The endpoint URL.</summary>
    public string Url { get; }

    /// <summary>The requested paths, in request order, repeats included.</summary>
    public IReadOnlyCollection<string> Paths => _paths.ToArray();

    /// <inheritdoc />
    public void Dispose() => _listener.Close();

    // HttpListener cannot bind port 0, so another port is tried when the chosen one was taken in the meantime.
    private static (HttpListener Listener, string Url) Start(Func<int> nextPort)
    {
        var attemptsRemaining = StartAttempts;
        while (true)
        {
            var url = $"http://localhost:{nextPort()}/";
            var listener = new HttpListener();
            try
            {
                listener.Prefixes.Add(url);
                listener.Start();
                return (listener, url);
            }
            catch (Exception exception)
            {
                listener.Close();
                if (exception is not HttpListenerException || --attemptsRemaining == 0)
                {
                    throw;
                }
            }
        }
    }

    private async Task ServeAsync()
    {
        while (_listener.IsListening)
        {
            HttpListenerContext context;
            try
            {
                context = await _listener.GetContextAsync();
            }
            catch (Exception exception) when (exception is HttpListenerException or ObjectDisposedException)
            {
                return;
            }

            using (var reader = new StreamReader(context.Request.InputStream, Encoding.UTF8))
            using (var document = JsonDocument.Parse(await reader.ReadToEndAsync()))
            {
                if (document.RootElement.TryGetProperty("Path", out var path))
                {
                    _paths.Enqueue(path.GetString()!);
                }
            }

            var body = Encoding.UTF8.GetBytes("""{"Parameters":[]}""");
            context.Response.ContentType = "application/x-amz-json-1.1";
            context.Response.ContentLength64 = body.Length;
            await context.Response.OutputStream.WriteAsync(body);
            context.Response.Close();
        }
    }
}
