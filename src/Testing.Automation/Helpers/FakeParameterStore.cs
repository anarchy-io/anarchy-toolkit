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
    private readonly HttpListener _listener = new();
    private readonly ConcurrentQueue<string> _paths = new();

    /// <summary>Starts listening on a free local port.</summary>
    public FakeParameterStore()
    {
        Url = $"http://localhost:{FreePorts.Next()}/";
        _listener.Prefixes.Add(Url);
        _listener.Start();
        _ = Task.Run(ServeAsync);
    }

    /// <summary>The endpoint URL.</summary>
    public string Url { get; }

    /// <summary>The requested paths, in request order, repeats included.</summary>
    public IReadOnlyCollection<string> Paths => _paths.ToArray();

    /// <inheritdoc />
    public void Dispose() => _listener.Close();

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
