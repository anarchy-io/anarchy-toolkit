using Anarchy.Toolkit.Runtime.Web.MockServer;
using Anarchy.Toolkit.Runtime.Web.MockServer.Entity;
using Anarchy.Toolkit.Runtime.Web.MockServer.Extensions.Microsoft.AspNetCore.Http;
using Anarchy.Toolkit.Testing;
using Anarchy.Toolkit.Testing.MockServer.Assertion;
using Anarchy.Toolkit.Testing.MockServer.Client;
using AwesomeAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace Anarchy.Toolkit.Tests.Unit.Runtime.Web.MockServer;

public class MockServerHostTest : TestCaseBase, IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly string _directory = Directory.CreateTempSubdirectory("mockserver-").FullName;
    private MockServerHost _host = null!;
    private HttpClient _client = null!;

    public async ValueTask InitializeAsync()
    {
        await File.WriteAllTextAsync(Path.Combine(_directory, "orders.json"), """
            [
              { "httpRequest": { "method": "GET", "path": "/orders/{id}" },
                "httpResponse": { "statusCode": 200, "body": { "id": 1 } } },
              { "httpRequest": { "method": "GET", "path": "/orders/42" },
                "httpResponse": { "statusCode": 410, "headers": { "X-Gone": ["yes"] }, "body": "gone" } },
              { "id": "once", "httpRequest": { "path": "/once" }, "httpResponse": { "statusCode": 204 }, "times": { "remainingTimes": 1 } }
            ]
            """, Ct);

        var options = new MockServerOptions
        {
            Port = 0,
            Verbosity = MockServerVerbosity.Quiet,
            RecordFile = Path.Combine(_directory, "requests.jsonl"),
        };
        options.ExpectationPaths.Add(_directory);

        _host = await MockServerHost.StartAsync(options, server => server
            .Use(async (context, next) => {
                if (context.Request.Headers.ContainsKey("X-Fail"))
                {
                    context.Response.StatusCode = 503;
                    context.GetMockServer().AnsweredBy = "fail middleware";
                    return;
                }
                if (context.Request.Headers.ContainsKey("X-Replace"))
                {
                    context.GetMockServer().Expectation = new MockExpectation { Id = "replacement", HttpRequest = new MockRequestMatcher { Path = "/replaced" }, HttpResponse = new MockResponse { StatusCode = 202 } };
                }

                if (context.Request.Headers.ContainsKey("X-Match-All"))
                {
                    context.GetMockServer().Expectation = new MockExpectation { Id = "fallback", HttpResponse = new MockResponse { StatusCode = 404 } };
                }

                await next(context);
                if (context.Request.Headers.ContainsKey("X-Clear-Label"))
                {
                    context.GetMockServer().AnsweredBy = null;
                }
            }, "fail middleware")
            .UseMiddleware<PassThroughMiddleware>()
            .AddExpectation("POST", "/code", 201, new { created = true }), Ct);
        _client = new HttpClient { BaseAddress = _host.BaseAddress };
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _host.DisposeAsync();
        Directory.Delete(_directory, true);
    }

    [Fact]
    public async Task Request_AnswersWithTheMostSpecificExpectation()
    {
        var templated = await _client.GetAsync("/orders/1", Ct);
        var exact = await _client.GetAsync("/orders/42", Ct);

        templated.StatusCode.Should().Be(HttpStatusCode.OK);
        templated.Content.Headers.ContentType!.MediaType.Should().Be("application/json");
        (await templated.Content.ReadAsStringAsync(Ct)).Should().Be("""{ "id": 1 }""");
        exact.StatusCode.Should().Be(HttpStatusCode.Gone);
        exact.Headers.GetValues("X-Gone").Should().Equal("yes");
        (await exact.Content.ReadAsStringAsync(Ct)).Should().Be("gone");
    }

    [Fact]
    public async Task Request_HonoursTimes()
    {
        (await _client.GetAsync("/once", Ct)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await _client.GetAsync("/once", Ct)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Request_RunsConsumerMiddlewaresAndCodeExpectations()
    {
        var failing = new HttpRequestMessage(HttpMethod.Get, "/orders/1") { Headers = { { "X-Fail", "1" } } };

        (await _client.SendAsync(failing, Ct)).StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await _client.PostAsync("/code", null, Ct)).StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task ControlApi_RecordsRequestsAndAcceptsRuntimeExpectations()
    {
        var put = await _client.PutAsync("/__mock/expectations", new StringContent(
            """{ "httpRequest": { "method": "POST", "path": "/runtime", "body": { "name": "x" } }, "httpResponse": { "statusCode": 202 } }""",
            Encoding.UTF8, "application/json"), Ct);
        put.StatusCode.Should().Be(HttpStatusCode.Created);

        var post = await _client.PostAsync("/runtime", new StringContent("""{ "name": "x", "extra": 1 }""", Encoding.UTF8, "application/json"), Ct);
        post.StatusCode.Should().Be(HttpStatusCode.Accepted);

        var recorded = await _client.GetFromJsonAsync<List<RecordedRequest>>("/__mock/requests?method=POST&path=/runtime", Ct);
        recorded.Should().ContainSingle().Which.MatchedExpectation.Should().Be("runtime (POST /runtime)");

        var lines = await File.ReadAllLinesAsync(Path.Combine(_directory, "requests.jsonl"), Ct);
        lines.Select(line => JsonSerializer.Deserialize<JsonElement>(line).GetProperty("path").GetString()).Should().Contain("/runtime");

        await _client.PostAsync("/__mock/reset", null, Ct);
        (await _client.GetFromJsonAsync<List<RecordedRequest>>("/__mock/requests", Ct)).Should().BeEmpty();
        (await _client.PostAsync("/runtime", null, Ct)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ControlApi_UsesOptionalAuthorizationCallbackOnlyForControlPaths()
    {
        var options = new MockServerOptions
        {
            Port = 0,
            Verbosity = MockServerVerbosity.Quiet,
            ControlApiAuthorization = (context, _) => Task.FromResult(context.Request.Headers["X-Control-Token"] == "test-token"),
        };
        await using var host = await MockServerHost.StartAsync(options, cancellationToken: Ct);
        using var client = new HttpClient { BaseAddress = host.BaseAddress };

        using var denied = await client.GetAsync("/__mock/health", Ct);
        denied.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        using var ordinary = await client.GetAsync("/orders/42", Ct);
        ordinary.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var request = new HttpRequestMessage(HttpMethod.Get, "/__mock/health");
        request.Headers.Add("X-Control-Token", "test-token");
        using var allowed = await client.SendAsync(request, Ct);
        allowed.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task StartupFailure_DisposesBuiltApplicationWithoutReplacingStartupFailure()
    {
        var startupFailure = new InvalidOperationException("startup failed");
        var disposalFailure = new InvalidOperationException("disposal failed");
        var service = new FailingStartupService(startupFailure, disposalFailure);
        var options = new MockServerOptions { Port = 0, Verbosity = MockServerVerbosity.Quiet };

        var start = async () => await MockServerHost.StartAsync(options, server => server.ConfigureServices(services => {
            services.AddSingleton<IHostedService>(_ => service);
        }), Ct);

        var exception = (await start.Should().ThrowAsync<InvalidOperationException>()).Which;
        exception.Should().BeSameAs(startupFailure);
        exception.Data["MockServerHost.StartupDisposalException"].Should().NotBeNull();
        service.DisposeCount.Should().Be(1);
    }

    [Fact]
    public async Task StartupCancellation_DisposesBuiltApplication()
    {
        using var cancellation = new CancellationTokenSource();
        var service = new BlockingStartupService();
        var options = new MockServerOptions { Port = 0, Verbosity = MockServerVerbosity.Quiet };
        var start = MockServerHost.StartAsync(options, server => server.ConfigureServices(services => {
            services.AddSingleton<IHostedService>(_ => service);
        }), cancellation.Token);

        await service.Started;
        cancellation.Cancel();
        Func<Task> wait = async () => await start;

        await wait.Should().ThrowAsync<OperationCanceledException>();
        service.DisposeCount.Should().Be(1);
    }

    [Theory]
    [InlineData("http://localhost:6001", true)]
    [InlineData("http://127.0.0.2:6001", true)]
    [InlineData("http://[::1]:6001", true)]
    [InlineData("http://0.0.0.0:6001", false)]
    [InlineData("http://[::]:6001", false)]
    [InlineData("http://192.0.2.10:6001", false)]
    public void IsLocalOnly_ClassifiesBoundAddresses(string address, bool expected) =>
        MockServerHost.IsLocalOnly(address).Should().Be(expected);

    [Theory]
    [InlineData("localhost", false, false)]
    [InlineData("0.0.0.0", false, true)]
    [InlineData("0.0.0.0", true, false)]
    public async Task Start_WarnsOnlyAboutRemoteListenersWithoutAuthorization(string bindHost, bool authorize, bool warns)
    {
        var options = new MockServerOptions { Host = bindHost, Port = 0, Verbosity = MockServerVerbosity.Quiet };
        if (authorize)
        {
            options.ControlApiAuthorization = (_, _) => Task.FromResult(false);
        }

        await using var host = await MockServerHost.StartAsync(options, cancellationToken: Ct);

        host.BaseAddress.Host.Should().Be("localhost");
        host.Log.After(0).Any(e => e.Level == MockServerLogLevel.Warning && e.Message.Contains("beyond loopback on http://")
            && e.Message.Contains("without ControlApiAuthorization")).Should().Be(warns);
    }

    [Fact]
    public async Task ControlApi_ListsMiddlewaresInOrder()
    {
        var middlewares = await _client.GetFromJsonAsync<List<MockServerMiddleware>>("/__mock/middlewares", Ct);

        middlewares.Should().Equal(
            new MockServerMiddleware(1, "fail middleware", "delegate"),
            new MockServerMiddleware(2, nameof(PassThroughMiddleware), "middleware"));
    }

    [Fact]
    public async Task ControlApi_ReturnsLogsWhateverTheVerbosity()
    {
        await _client.GetAsync("/orders/1", Ct);
        await _client.GetAsync("/nothing", Ct);

        var logs = await _client.GetFromJsonAsync<List<MockServerLogEntry>>("/__mock/logs", Ct);

        logs.Should().Contain(e => e.Level == MockServerLogLevel.Request && e.Request!.Path == "/orders/1");
        logs.Should().Contain(e => e.Level == MockServerLogLevel.Warning && e.Message.Contains("/nothing"));
        logs.Select(e => e.Sequence).Should().BeInAscendingOrder();

        var after = await _client.GetFromJsonAsync<List<MockServerLogEntry>>($"/__mock/logs?after={logs[^1].Sequence}", Ct);
        after.Should().NotContain(e => e.Request != null && e.Request.Path == "/orders/1");
    }

    [Fact]
    public async Task Unmatched_CountsMissesAndMatchAllAnswersByTheExpectationThatAnswered()
    {
        using var control = new MockServerClient(_client);
        await _client.GetAsync("/no-match", Ct);
        await control.AddExpectationJsonAsync("""
            [{ "id": "fallback", "priority": -1000, "httpRequest": {}, "httpResponse": { "statusCode": 404 } },
             { "id": "ordinary", "priority": 10, "httpRequest": { "path": "/ordinary" } }]
            """, Ct);
        await _client.GetAsync("/caught", Ct);
        await _client.GetAsync("/ordinary", Ct);
        using var middleware = new HttpRequestMessage(HttpMethod.Get, "/middleware") { Headers = { { "X-Fail", "1" } } };
        await _client.SendAsync(middleware, Ct);
        using var replacement = new HttpRequestMessage(HttpMethod.Get, "/replaced") { Headers = { { "X-Replace", "1" } } };
        await _client.SendAsync(replacement, Ct);
        using var toMatchAll = new HttpRequestMessage(HttpMethod.Get, "/ordinary") { Headers = { { "X-Match-All", "1" } } };
        await _client.SendAsync(toMatchAll, Ct);
        using var clearLabel = new HttpRequestMessage(HttpMethod.Get, "/ordinary") { Headers = { { "X-Clear-Label", "1" } } };
        await _client.SendAsync(clearLabel, Ct);

        var unmatched = await control.GetUnmatchedRequestsAsync(Ct);
        unmatched.Select(r => r.Path).Should().Equal("/no-match", "/caught", "/ordinary");
        var records = await control.GetRequestsAsync(cancellationToken: Ct);
        records.Single(r => r.Path == "/caught").MatchedMatchAll.Should().BeTrue();
        records.Single(r => r.Path == "/replaced").MatchedExpectationId.Should().Be("replacement");
        records.Single(r => r.Path == "/replaced").MatchedMatchAll.Should().BeFalse();
        records.Single(r => r.Path == "/middleware").MatchedExpectationId.Should().BeNull();
        records.Last(r => r.Path == "/ordinary").WasUnmatched.Should().BeFalse();
        var assert = async () => await control.AssertNoUnmatchedRequestsAsync(Ct);
        (await assert.Should().ThrowAsync<Exception>()).WithMessage("*3*no-match*caught*");
        await control.AssertReceivedAsync("ordinary", times: 2, cancellationToken: Ct);
        var wrongCount = async () => await control.AssertReceivedAsync("ordinary", times: 1, cancellationToken: Ct);
        (await wrongCount.Should().ThrowAsync<Exception>()).WithMessage("*ordinary*1 time(s)*2 time(s)*");
        await control.ResetAsync(Ct);
        await control.AssertNoUnmatchedRequestsAsync(Ct);
    }

    [Fact]
    public async Task StrictLoading_RejectsStartupAndKeepsPreviousExpectationsOnReload()
    {
        var path = Path.Combine(_directory, "strict.json");
        await File.WriteAllTextAsync(path, """{ "id": "valid", "httpRequest": { "path": "/strict" } }""", Ct);
        var options = new MockServerOptions { Port = 0, StrictExpectations = true, Verbosity = MockServerVerbosity.Quiet };
        options.ExpectationPaths.Add(path);
        await using var host = await MockServerHost.StartAsync(options, cancellationToken: Ct);
        using var http = new HttpClient { BaseAddress = host.BaseAddress };

        await File.WriteAllTextAsync(path, """{ "httpRequest": { "pathParameters": {} } }""", Ct);
        (await http.PostAsync("/__mock/reload", null, Ct)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await http.GetAsync("/strict", Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        var add = await http.PutAsync("/__mock/expectations", new StringContent("""{ "httpForward": {} }""", Encoding.UTF8, "application/json"), Ct);
        add.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        Func<Task> start = async () => {
            await using var unexpected = await MockServerHost.StartAsync(options, cancellationToken: Ct);
        };
        (await start.Should().ThrowAsync<InvalidOperationException>()).WithMessage("*pathParameters*");
    }

    [Fact]
    public async Task NormalLoading_WarnsAndContinuesToUseSupportedParts()
    {
        var path = Path.Combine(_directory, "warning.json");
        await File.WriteAllTextAsync(path, """{ "httpRequest": { "path": "/warning", "cookies": {} }, "httpResponse": { "statusCode": 202 } }""", Ct);
        var options = new MockServerOptions { Port = 0, Verbosity = MockServerVerbosity.Quiet };
        options.ExpectationPaths.Add(path);
        await using var host = await MockServerHost.StartAsync(options, cancellationToken: Ct);
        using var http = new HttpClient { BaseAddress = host.BaseAddress };

        (await http.GetAsync("/warning", Ct)).StatusCode.Should().Be(HttpStatusCode.Accepted);
        var logs = await http.GetFromJsonAsync<List<MockServerLogEntry>>("/__mock/logs", Ct);
        logs.Should().Contain(entry => entry.Level == MockServerLogLevel.Warning && entry.Message.Contains("cookies"));
        var add = await http.PutAsync("/__mock/expectations", new StringContent("""{ "httpRequest": { "not": true } }""", Encoding.UTF8, "application/json"), Ct);
        add.StatusCode.Should().Be(HttpStatusCode.Created);
        logs = await http.GetFromJsonAsync<List<MockServerLogEntry>>("/__mock/logs", Ct);
        logs.Should().Contain(entry => entry.Level == MockServerLogLevel.Warning && entry.Message.Contains(".not"));
    }

    [Theory]
    [InlineData("""{ "httpRequest": null }""")]
    [InlineData("""{ "httpResponse": null }""")]
    [InlineData("""[{ "httpRequest": { "path": "/added" } }, { "httpRequest": null }]""")]
    public async Task ControlApi_RejectsNullMembersWithoutChangingExpectations(string json)
    {
        var count = _host.Expectations.All.Count;

        using var body = new StringContent(json, Encoding.UTF8, "application/json");
        using var put = await _client.PutAsync("/__mock/expectations", body, Ct);
        using var valid = await _client.GetAsync("/orders/1", Ct);

        put.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        _host.Expectations.All.Should().HaveCount(count);
        valid.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Reload_GivenNullMember_KeepsTheActiveExpectations(bool strict)
    {
        var changed = Path.Combine(_directory, "changed.json");
        var valid = Path.Combine(_directory, "valid.json");
        await File.WriteAllTextAsync(changed, """{ "httpRequest": { "path": "/changed" } }""", Ct);
        await File.WriteAllTextAsync(valid, """{ "httpRequest": { "path": "/valid" } }""", Ct);
        var options = new MockServerOptions { Port = 0, StrictExpectations = strict, Verbosity = MockServerVerbosity.Quiet };
        options.ExpectationPaths.Add(changed);
        options.ExpectationPaths.Add(valid);
        await using var host = await MockServerHost.StartAsync(options, cancellationToken: Ct);
        using var http = new HttpClient { BaseAddress = host.BaseAddress };

        await File.WriteAllTextAsync(valid, """{ "httpRequest": { "path": "/replacement" } }""", Ct);
        await File.WriteAllTextAsync(changed, """{ "httpRequest": null }""", Ct);
        using var reload = await http.PostAsync("/__mock/reload", null, Ct);
        using var previousValid = await http.GetAsync("/valid", Ct);
        using var previousChanged = await http.GetAsync("/changed", Ct);
        using var replacement = await http.GetAsync("/replacement", Ct);

        reload.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        previousValid.StatusCode.Should().Be(HttpStatusCode.OK);
        previousChanged.StatusCode.Should().Be(HttpStatusCode.OK);
        replacement.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Start_GivenCodeExpectationWithNullMember_Fails()
    {
        var options = new MockServerOptions { Port = 0, Verbosity = MockServerVerbosity.Quiet };
        Func<Task> start = async () => {
            await using var unexpected = await MockServerHost.StartAsync(options,
                server => server.AddExpectation(new MockExpectation { HttpRequest = null! }), Ct);
        };

        await start.Should().ThrowAsync<ArgumentException>().WithMessage("*must not be null*");
    }

    [Fact]
    public async Task Unmatched_AndDumpRespectRecordLimitAndReset()
    {
        await using var host = await MockServerHost.StartAsync(new MockServerOptions
        {
            Port = 0,
            RecordLimit = 2,
            Verbosity = MockServerVerbosity.Quiet,
        }, cancellationToken: Ct);
        using var http = new HttpClient { BaseAddress = host.BaseAddress };
        using var control = new MockServerClient(http);
        await http.GetAsync("/first", Ct);
        await http.GetAsync("/second", Ct);
        await http.GetAsync("/third", Ct);
        (await control.GetUnmatchedRequestsAsync(cancellationToken: Ct)).Select(r => r.Path).Should().Equal("/second", "/third");
        using var output = new StringWriter();
        await control.DumpLogAsync(output, Ct);
        output.ToString().Should().Contain("/second").And.Contain("/third").And.NotContain("/first");
        await control.ResetAsync(Ct);
        (await control.GetUnmatchedRequestsAsync(cancellationToken: Ct)).Should().BeEmpty();
    }

    private sealed class PassThroughMiddleware(RequestDelegate next)
    {
        public Task InvokeAsync(HttpContext context) => next(context);
    }

    private sealed class FailingStartupService(InvalidOperationException startupFailure, InvalidOperationException disposalFailure) : IHostedService, IAsyncDisposable
    {
        public int DisposeCount { get; private set; }

        public Task StartAsync(CancellationToken cancellationToken) => Task.FromException(startupFailure);

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public ValueTask DisposeAsync()
        {
            DisposeCount++;
            return ValueTask.FromException(disposalFailure);
        }
    }

    private sealed class BlockingStartupService : IHostedService, IDisposable
    {
        private readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task Started => _started.Task;

        public int DisposeCount { get; private set; }

        public Task StartAsync(CancellationToken cancellationToken)
        {
            _started.TrySetResult();
            return Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public void Dispose() => DisposeCount++;
    }
}
