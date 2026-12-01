# Anarchy.Toolkit.Testing.MockServer

> Part of [Anarchy I/O Toolkit](https://anarchy-io.github.io/anarchy-toolkit/overview/), a .NET developer platform · **Pillar:** [Infrastructure](https://anarchy-io.github.io/anarchy-toolkit/overview/#the-three-pillars) · **Layer:** Testing kit · [Package catalog](https://anarchy-io.github.io/anarchy-toolkit/packages/)

Test helpers for [Anarchy.Toolkit.Runtime.Web.MockServer](https://www.nuget.org/packages/Anarchy.Toolkit.Runtime.Web.MockServer):
assert which requests the mock server received.

```bash
dotnet add package Anarchy.Toolkit.Testing.MockServer
```

- `MockServerClient` talks to the server's `/__mock` control API: received requests, runtime expectations, resets.
- `RecordedRequestAssertions` assert on what was received (`ShouldHaveReceived`, `ShouldNotHaveReceived`, `ShouldAllHaveBeenMatched`, `AssertReceivedAsync` by method and path or by expectation id, `AssertNoUnmatchedRequestsAsync`), with failures listing the requests that were actually received.
- `RecordedRequestsFile.Read` reads the JSON-lines file written with `--record`, so you can assert after the server stopped.
- `MockServerFixture` connects to the server at `MOCKSERVER_URL` (set by the Anarchy `IMockServerBuild` targets), or spawns one with `MockServerProcess`. Relative `ExpectationPaths` and globs resolve against the test output (`AppContext.BaseDirectory`); `MockServerProcessOptions` also sets `Port`, `MaxLogEntries` (requests kept for verification, `--record-limit`) and `LogLevel`.

## When to use it

Use it in integration and end-to-end tests whose application calls HTTP services that the mock server stands in for.
Most of the time the mock server is started outside the tests (by Anarchy automation or a Makefile), so tests only assert. Spawning
it from the tests is there for when they run on their own, e.g. from an IDE.

## How to use it

Copy the expectation folder to the test output so the spawned server finds it, whatever the working directory:

```xml
<ItemGroup>
  <None Include="mocks/**" CopyToOutputDirectory="PreserveNewest" />
</ItemGroup>
```

```csharp
public sealed class IdentityMockServer : MockServerFixture
{
    // Only used when MOCKSERVER_URL is not set and the fixture spawns the server itself.
    protected override void Configure(MockServerProcessOptions options) => options.ExpectationPaths.Add("mocks");
}

public class UserRegistrationTests(IdentityMockServer mock) : IClassFixture<IdentityMockServer>
{
    [Fact]
    public async Task Register_CreatesTheUserInTheIdentityService()
    {
        await mock.Client.ResetAsync();
        await mock.Client.AddExpectationAsync("POST", "/clients/{id}/users", 201);

        // … call the application, configured to reach the identity service at mock.BaseAddress …

        var requests = await mock.Client.AssertReceivedAsync("POST", "/clients/{id}/users", times: 1);
        requests[0].BodyAs<CreateUserRequest>()!.Email.Should().Be("jane.doe@example.com");
        await mock.Client.AssertNoUnmatchedRequestsAsync();
    }
}
```

Paths in assertions are exact, `{param}` templates or regular expressions, as in expectations. `MockServerProcess`
runs the `Anarchy.Toolkit.Runtime.Web.MockServer` assembly copied next to the tests, or `dotnet run`s
`MockServerProcessOptions.ProjectPath` when you have a host of your own; it stops the server, and everything it started,
on dispose.

## Releases

See the [release notes](RELEASE-NOTES.md) for the complete release history.
