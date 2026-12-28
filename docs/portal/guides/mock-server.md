# Mock Server

How to stand in for the HTTP services an application calls, in integration and end-to-end tests and while developing:
`Anarchy.Toolkit.Runtime.Web.MockServer` (the server), `Anarchy.Toolkit.Testing.MockServer` (assertions) and the
`IMockServerBuild` targets (lifecycle). The package READMEs list every option; this guide is about choosing and
combining them.

## What to use when

| Need | Use |
|---|---|
| Fixed answers for an upstream API | Expectation files (`tests/mocks/**/*.json`), loaded with `--expectations` / `MockServerExpectations`. |
| Answers that depend on the request (computed bodies, fake auth) | A middleware in your own host (`server.Use(...)`), see [Your own host](#your-own-host). |
| A test that needs one specific answer | A runtime expectation: `MockServerClient.AddExpectationAsync`, reset with `ResetAsync`. |
| Asserting what the application sent | `AssertReceivedAsync` / `ShouldHaveReceived` while the server runs, or `RecordedRequestsFile.Read` afterwards. |
| Failing on calls nothing mocks | `AssertNoUnmatchedRequestsAsync()` while running, or `ShouldAllHaveBeenMatched()` on recorded requests. |
| Starting it around the tests | `make test_integration_mocked` / `make test_end_to_end_mocked` (exposes `MOCKSERVER_URL`). |
| Keeping mocks in step with an OpenAPI document | `make mock_server_sync_openapi SPEC=<file-or-url>`. |
| Recording a real upstream's answers as expectations | A forwarding middleware, see [Recording a real upstream](#recording-a-real-upstream). |
| Editing expectations while the server runs | `--watch` (or `ARGS=--watch`), or `POST /__mock/reload`. |
| Looking at what happened | The UI at `/__mock/ui` (with `Anarchy.Toolkit.Runtime.Web.MockServer.Ui` and `.UseUi()`), `-v detailed`, or `GET /__mock/logs`. |

## Setting it up

1. Add a runnable project whose name ends in `MockServer` (for example `tests/MockServer`, which
   `anarchy-toolkit bootstrap --with-mock-server` creates with the UI and a `mocks` folder), referencing
   `Anarchy.Toolkit.Runtime.Web.MockServer`, with `return await MockServerEntryPoint.RunAsync(args);` as its `Program.cs`.
2. Implement `IMockServerBuild` in `build/Build.cs` and point it at the expectations, in
   `.fallout/parameters.json` (`"MockServerExpectations": ["tests/mocks"]`) or in code.
3. Point the application's upstream base URLs at the mock server in its test settings. The targets set
   `MOCKSERVER_URL`; tests that run on their own (from an IDE) use a `MockServerFixture`, which spawns the server
   when that variable is missing.
4. Run `make test_end_to_end_mocked`: it starts the server, runs the tests, records every request to
   `artifacts/mock-server/requests.jsonl` and stops it.

Stop any running background mock server with the version that started it before upgrading. `mock_server_stop`
requires a verifiable process identity and retires older state it cannot verify without signaling the process.

### Control API exposure

Keep the listener on its default `localhost` when only local clients need it. Setting `--host` or `MOCKSERVER_HOST`
to a non-loopback address exposes the `/__mock` control API to reachable clients. It can return captured headers and
bodies and let clients change or clear expectations and records. A non-loopback binding still has no authentication
by default. Startup then warns and names the address actually bound, but still starts; the banner, `BaseAddress` and
ready line keep showing `localhost` for a wildcard or `127.0.0.1` listener.

If you own the host, set `MockServerOptions.ControlApiAuthorization` to validate access to `/__mock`, including the
default `/__mock/ui` route. The callback receives the HTTP context and request-abort token; returning `false` sends
`401 Unauthorized`. For a console host, assign it through `server.Options` in `MockServerEntryPoint.RunAsync`'s
configuration callback. The rule also applies to `/__mock/health`, so account for health probes when configuring it.
Protect any UI mounted outside `/__mock` separately and keep the listener behind appropriate network and transport
controls. With the callback unset, the control API remains unauthenticated.

## Expectations

Expectations use [MockServer](https://www.mock-server.com/)'s JSON shape: one object or an array per file, with `httpRequest` (method, path, query, headers, body matchers)
and `httpResponse` (status, headers, body, delay), plus `priority` and `times`. Paths can be exact, `{id}` templates
or regular expressions. Keep one file per upstream endpoint or scenario, under a folder per upstream.

A source may be a file, a directory (all JSON files recursively), or a glob. An empty `httpRequest` matches every
request; it is an ordinary expectation, not automatically an error. Query and header values support exact and regex
strings or arrays; request bodies support raw strings, partial JSON, JSON with `matchType: STRICT`, STRING with
`subString`, and REGEX. Responses support status, headers, raw/JSON/STRING bodies and delay. This is a subset, not a
complete mock-server.com implementation.

Unknown or unsupported expectation envelope members (for example `pathParameters`, cookies, `not`, `httpForward`,
callbacks and templates), unsupported body matcher types such as JSON_PATH and JSON_SCHEMA, and object-valued
header/query matchers produce warnings with a file and member path. Raw JSON payload properties are not checked as
expectation members. The default still loads the supported parts, so ignoring a matcher may make it match more broadly;
inspect the warnings. Pass `--strict`, set `MOCKSERVER_STRICT=true`, or set `MockServerOptions.StrictExpectations` to
reject files or runtime additions with warnings. A strict reload that fails leaves the previous expectations in place.
An explicit `null` `httpRequest` or `httpResponse` is invalid in either mode; a reload containing one leaves the
previous expectations in place. Omitting either member still uses its default.
Warnings also appear in `/__mock/logs`; reload responses include warnings and errors. The legacy `Parse(json)` API
continues to parse without reporting warnings; use its validation overload when loading JSON yourself.

### Loading in both fixture modes

The standalone host accepts `--expectations /absolute/path/to/expectations` (repeatable),
`MOCKSERVER_EXPECTATIONS` (semicolon-separated), or the build's `EXPECTATIONS`/`mockServer.expectations` settings;
there, relative paths resolve against the server's working directory.

For a fixture that spawns its own server, configure `ExpectationPaths` in `Configure`. Relative paths and globs are
resolved against the test output directory (`AppContext.BaseDirectory`), not the working directory, so the same
fixture works from `dotnet test`, an IDE or the make targets; absolute paths are used as they are. Copy the expectation
folder to the test output in the test project:

```xml
<ItemGroup>
  <None Include="MockServer/expectations/**" CopyToOutputDirectory="PreserveNewest" />
</ItemGroup>
```

```csharp
public sealed class UpstreamMocks : MockServerFixture
{
    protected override void Configure(MockServerProcessOptions options)
    {
        options.ExpectationPaths.Add("MockServer/expectations"); // or a glob: "MockServer/expectations/**/*.json"
        options.Port = 0;                                        // optional: any free port; default 6001 or the next free one
        options.MaxLogEntries = 5000;                            // optional: requests kept for verification (--record-limit)
        options.LogLevel = MockServerVerbosity.Quiet;            // optional: --verbosity
        options.Arguments.Add("--strict");                       // optional: any other server argument
    }
}
```

`MockServerProcessOptions` also has `RecordFile`, `KillTimeout`, `StartupTimeout`, `Output` (receives the server's
output lines) and `ProjectPath` (run a host of your own instead of the packaged one).

When `MOCKSERVER_URL` is set, the fixture connects to that external server and **does not call `Configure`**. Start the
external host with its own expectation sources and options; setting fixture paths does not upload files to it.
`mock.BaseUrlFor("inventory")` gives `<server-url>/inventory/` for an application configuration override. Use one
service path segment and include the trailing slash when constructing relative request URLs.

## Asserting

```csharp
public class QuoteTests(CarriersMockServer mock) : IClassFixture<CarriersMockServer>
{
    [Fact]
    public async Task Quote_AsksEveryCarrier()
    {
        await mock.Client.ResetAsync(TestContext.Current.CancellationToken);
        // … call the application …
        await mock.Client.AssertReceivedAsync("POST", "/carriers/{carrier}/quotes", times: 2);
    }
}
```

To check a whole run instead, after the server stopped, read the record file and fail on anything no expectation
answered:

```csharp
RecordedRequestsFile.Read("artifacts/mock-server/requests.jsonl").ShouldAllHaveBeenMatched();
```

A request is **unmatched** when no expectation matched it, or when the only expectation that answered it is a
match-all one: an empty `httpRequest` (no method, path, query, header or body matcher). A catch-all fallback therefore
does not hide calls nothing specific mocks. The classification uses the expectation that actually answered, including
one a middleware swapped in; a middleware that answers itself should set `AnsweredBy`, otherwise the request is
unmatched. Each recorded request carries `MatchedExpectationId` and `MatchedMatchAll`.

```csharp
await mock.Client.AssertNoUnmatchedRequestsAsync(TestContext.Current.CancellationToken);
await mock.Client.AssertReceivedAsync("create-order", times: 1, cancellationToken: TestContext.Current.CancellationToken);
// In a test failure handler, write retained request details to the test output:
using var output = new StringWriter();
await mock.Client.DumpLogAsync(output, TestContext.Current.CancellationToken);
testOutput.WriteLine(output.ToString());
```

`AssertReceivedAsync(expectationId, times)` checks how often the expectation with that `id` answered (at least once when
`times` is omitted). `times` is a plain `int` here, so a call with a second string argument is always the
method-and-path overload. The control API equivalent of the unmatched check is `GET /__mock/unmatched`; on a record file use
`ShouldHaveNoUnmatchedRequests()`. Older record files carry neither field, so only requests nothing answered count there.
`ShouldAllHaveBeenMatched` keeps its original behavior: it only fails on requests nothing answered.

The live assertion and dump inspect only retained in-memory requests, bounded by `--record-limit` (default 1000;
`0` retains all; `MaxLogEntries` on a spawned fixture). Set an adequate limit for a run or use the JSON-lines record file for full history. `ResetAsync`
clears in-memory requests and runtime expectations, not file-backed expectations or the append-only record file. A
shared external server also shares this state: coordinate resets and assertions between fixtures. Request dumps can
contain headers and bodies, so handle them as potentially sensitive test artifacts.

## Your own host

When fixed answers are not enough, write the host's `Program.cs` yourself and plug in middlewares. They run after
expectation matching: `context.GetMockServer()` gives the parsed request and the matched `Expectation` (or
`null`), and a middleware either answers (setting `AnsweredBy`, which the records and the UI show) or calls `next`.

```csharp
return await MockServerEntryPoint.RunAsync(args, server => server
    .AddExpectationsFrom("tests/mocks")
    .Use(async (context, next) => {
        var mock = context.GetMockServer();
        if (mock.Expectation is null && mock.Request.Path.StartsWith("/stock", StringComparison.Ordinal))
        {
            await context.Response.WriteAsJsonAsync(new { available = 3 });
            mock.AnsweredBy = "stock middleware";
            return;
        }
        await next(context);
    }, name: "stock middleware"));
```

## Sharing mocks across solutions

The toolkit ships no mock content for any identity provider or upstream service. A team that owns an API can publish a
package with an extension method on `MockServerBuilder` (for example `AddOrdersApiMock(this MockServerBuilder)`) that adds
its expectations and, where answers must be computed (a token endpoint, signed or time-dependent values), a middleware
through `Use(..., name: ...)`. Consumers pass any values (issuer, audience, claims) as arguments. Static JSON
expectations can instead be shipped as package content or a preset file and added with `AddExpectationsFrom`.

```csharp
public static class OrdersApiMockExtensions
{
    public static MockServerBuilder AddOrdersApiMock(this MockServerBuilder server, string issuer) => server
        .AddExpectationsFrom(Path.Combine(AppContext.BaseDirectory, "mocks", "orders"))
        .Use(async (context, next) => {
            var mock = context.GetMockServer();
            if (mock.Expectation is null && mock.Request.Path == "/orders/token")
            {
                await context.Response.WriteAsJsonAsync(new { issuer, access_token = "test-token" });
                mock.AnsweredBy = "orders token middleware";
                return;
            }
            await next(context);
        }, name: "orders token middleware");
}

return await MockServerEntryPoint.RunAsync(args, server => server.AddOrdersApiMock(issuer: "https://issuer.test"));
```

Applications point their upstream base URL at `MOCKSERVER_URL`.

## Recording a real upstream

The server has no built-in proxy mode: recording is rare (refreshing mocks after an upstream changed), needs
credentials and decisions about what to keep, and fits in one middleware. Forward what no expectation matches to the
real service and save each answer as an expectation file, then review the files, strip anything sensitive and commit
them:

```csharp
using var upstream = new HttpClient { BaseAddress = new Uri(Environment.GetEnvironmentVariable("RECORD_UPSTREAM")!) };
var output = Path.GetFullPath("tests/mocks/recorded");
Directory.CreateDirectory(output);

return await MockServerEntryPoint.RunAsync(args, server => server
    .AddExpectationsFrom("tests/mocks")
    .Use(async (context, next) => {
        var mock = context.GetMockServer();
        if (mock.Expectation is not null || upstream.BaseAddress is null)
        {
            await next(context);
            return;
        }

        var request = mock.Request;
        using var forward = new HttpRequestMessage(new HttpMethod(request.Method), request.Path + context.Request.QueryString);
        if (request.Body is { Length: > 0 } body)
            forward.Content = new StringContent(body, Encoding.UTF8, context.Request.ContentType ?? "application/json");
        using var response = await upstream.SendAsync(forward, context.RequestAborted);
        var content = await response.Content.ReadAsStringAsync(context.RequestAborted);

        var expectation = new JsonObject {
            ["httpRequest"] = new JsonObject { ["method"] = request.Method, ["path"] = request.Path },
            ["httpResponse"] = new JsonObject {
                ["statusCode"] = (int)response.StatusCode,
                ["headers"] = new JsonObject { ["Content-Type"] = new JsonArray(response.Content.Headers.ContentType?.ToString() ?? "application/json") },
                ["body"] = content
            }
        };
        // Only the hash enters the filename, so URL path characters cannot become filesystem separators.
        var key = Encoding.UTF8.GetBytes($"{request.Method}\n{request.Path}");
        var name = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(key)) + ".json";
        await File.WriteAllTextAsync(Path.Combine(output, name),
            expectation.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), context.RequestAborted);

        context.Response.StatusCode = (int)response.StatusCode;
        context.Response.ContentType = response.Content.Headers.ContentType?.ToString();
        await context.Response.WriteAsync(content, context.RequestAborted);
        mock.AnsweredBy = "recording proxy";
    }, name: "recording proxy"));
```

Run it with `RECORD_UPSTREAM=https://… make mock_server`, exercise the application, and stop it. The resulting filenames
are stable for the same method and path, so another recording for that pair replaces the previous example. The saved
request only contains the method and path: the example doesn't store credentials, query parameters, request headers,
or the request body. It saves the response status, content type and body, with no other response headers. Review the
saved body before committing. For several answers on one path, use separate fixtures and add the approved query,
header or body matchers to distinguish them. The toolkit's unit tests run this recipe.

## What it covers

Matching on JSON bodies, regular expressions, `times` and `priority` follow [MockServer](https://www.mock-server.com/)'s expectation format. Callbacks, templates (Velocity, JavaScript) and proxy forwarding are not built in: write a middleware, such as the [recording middleware](#recording-a-real-upstream), and assert on what was received with `AssertReceivedAsync` / `ShouldHaveReceived`, or on unmocked calls with `ShouldAllHaveBeenMatched`. `IMockServerBuild` starts the server around the tests, so no container is needed.
