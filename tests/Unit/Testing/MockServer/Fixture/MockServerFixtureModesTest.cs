using Anarchy.Toolkit.Runtime.Web.MockServer;
using Anarchy.Toolkit.Runtime.Web.MockServer.Entity;
using Anarchy.Toolkit.Testing.MockServer.Assertion;
using Anarchy.Toolkit.Testing.MockServer.Fixture;
using AwesomeAssertions;
using System.Net;

namespace Anarchy.Toolkit.Tests.Unit.Testing.MockServer.Fixture;

[CollectionDefinition(nameof(MockServerEnvironment), DisableParallelization = true)]
public sealed class MockServerEnvironment
{
}

[Collection(nameof(MockServerEnvironment))]
public class MockServerFixtureModesTest
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Fixture_LoadsAbsoluteExpectationsInSpawnedMode_AndUsesExternalServerWithoutConfiguringIt()
    {
        var original = Environment.GetEnvironmentVariable(MockServerFixture.UrlEnvironmentVariable);
        var directory = Directory.CreateTempSubdirectory("mock-fixture-").FullName;
        try
        {
            await File.WriteAllTextAsync(Path.Combine(directory, "expectations.json"),
                """{ "id": "from-file", "httpRequest": { "path": "/inventory/items" }, "httpResponse": { "statusCode": 201 } }""", Ct);
            Environment.SetEnvironmentVariable(MockServerFixture.UrlEnvironmentVariable, null);
            var spawned = new ConfiguredFixture(directory);
            try
            {
                await spawned.InitializeAsync();
                spawned.IsSpawned.Should().BeTrue();
                spawned.Configured.Should().BeTrue();
                spawned.BaseUrlFor("inventory").Should().Be($"{spawned.BaseAddress.ToString().TrimEnd('/')}/inventory/");
                using var http = new HttpClient();
                using var response = await http.GetAsync(spawned.BaseUrlFor("inventory") + "items", Ct);
                response.StatusCode.Should().Be(HttpStatusCode.Created);
            }
            finally
            {
                await spawned.DisposeAsync();
            }

            var options = new MockServerOptions { Port = 0, Verbosity = MockServerVerbosity.Quiet };
            options.ExpectationPaths.Add(directory);
            await using var host = await MockServerHost.StartAsync(options, cancellationToken: Ct);
            Environment.SetEnvironmentVariable(MockServerFixture.UrlEnvironmentVariable, host.BaseAddress.ToString());
            var external = new ConfiguredFixture("not-used");
            try
            {
                await external.InitializeAsync();
                external.IsSpawned.Should().BeFalse();
                external.Configured.Should().BeFalse();
                using var http = new HttpClient();
                using var response = await http.GetAsync(external.BaseUrlFor("inventory") + "items", Ct);
                response.StatusCode.Should().Be(HttpStatusCode.Created);
            }
            finally
            {
                await external.DisposeAsync();
            }
        }
        finally
        {
            Environment.SetEnvironmentVariable(MockServerFixture.UrlEnvironmentVariable, original);
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task Fixture_ResolvesRelativeExpectationPathsAgainstTheTestOutput()
    {
        var original = Environment.GetEnvironmentVariable(MockServerFixture.UrlEnvironmentVariable);
        var relative = Path.Combine("mock-fixture-relative-" + Guid.NewGuid().ToString("N"), "expectations");
        var directory = Path.Combine(AppContext.BaseDirectory, relative);
        Directory.CreateDirectory(directory);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(directory, "relative.json"),
                """{ "id": "relative", "httpRequest": { "path": "/relative" }, "httpResponse": { "statusCode": 202 } }""", Ct);
            Environment.SetEnvironmentVariable(MockServerFixture.UrlEnvironmentVariable, null);
            var fixture = new ConfiguredFixture(Path.Combine(relative, "*.json"), maxLogEntries: 1, logLevel: MockServerVerbosity.Quiet);
            try
            {
                await fixture.InitializeAsync();
                using var http = new HttpClient();
                using var first = await http.GetAsync(new Uri(fixture.BaseAddress, "/relative"), Ct);
                first.StatusCode.Should().Be(HttpStatusCode.Accepted);
                using var second = await http.GetAsync(new Uri(fixture.BaseAddress, "/relative"), Ct);
                second.StatusCode.Should().Be(HttpStatusCode.Accepted);
                // MaxLogEntries = 1 is --record-limit: only the latest request is retained for verification.
                await fixture.Client.AssertReceivedAsync("relative", times: 1, cancellationToken: Ct);
            }
            finally
            {
                await fixture.DisposeAsync();
            }
        }
        finally
        {
            Environment.SetEnvironmentVariable(MockServerFixture.UrlEnvironmentVariable, original);
            Directory.Delete(Path.GetDirectoryName(directory)!, recursive: true);
        }
    }

    private sealed class ConfiguredFixture(string path, int? maxLogEntries = null, MockServerVerbosity? logLevel = null) : MockServerFixture
    {
        public bool Configured { get; private set; }

        protected override void Configure(MockServerProcessOptions options)
        {
            Configured = true;
            options.Port = 0;
            options.ExpectationPaths.Add(path);
            options.Arguments.Add("--strict");
            options.Verbosity = "quiet";
            options.MaxLogEntries = maxLogEntries;
            options.LogLevel = logLevel;
        }
    }
}
