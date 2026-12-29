# Testing

This convention explains how test cases and shared test resources are named and organized in the toolkit. A test or fixture must be easy to locate from the type it exercises.

> **Recommendation, not a requirement.** The packages work without following this convention. It is a rule only for code in the toolkit repository (see [Contributing](https://anarchy-io.github.io/anarchy-toolkit/contributing/)); applications can adopt it, adapt it or skip it. [Opting out or adapting](#opting-out-or-adapting) explains how.

## Why

One project per test kind lets the build run each level on its own (unit tests before packing, integration with containers, end-to-end with the mock server), and naming that mirrors `src/` makes a test easy to find. See [ADR 0009](../decisions/0009-xunit-v3-on-mtp.md) and [ADR 0008](../decisions/0008-test-levels.md).

## Test layout

Test projects are never published, so there is **one test project per test kind**, not one per package. This repository has `tests/Unit/Unit.csproj`, `tests/Integration/Integration.csproj` and `tests/EndToEnd/EndToEnd.csproj`. Inside each, the tests mirror the source tree twice: a folder path built from the name of the `src/` project under test (one folder per dot-separated segment), then the SUT's own path inside that project.

```text
src/
└── Core.Events/
    └── Domain/
        └── DomainEventHandlerDispatcher.cs

tests/
└── Unit/
    ├── Unit.csproj
    └── Core/
        └── Events/
            └── Domain/
                └── DomainEventHandlerDispatcherTest.cs
```

- **One test project per kind**: `tests/<Kind>/<Kind>.csproj` (`tests/Unit/Unit.csproj`). It references every `src/` project it tests.
- **One folder per tested project**, built from the `src/` project name with each dot-separated segment as a nested folder: `src/Core` → `Core/`, `src/Core.Events` → `Core/Events/`, `src/Infrastructure.Persistence.Db.Postgres` → `Infrastructure/Persistence/Db/Postgres/`, `src/Runtime.Web.Ui` → `Runtime/Web/Ui/`. The tests of a project therefore sit next to the folders of the projects that extend its name (`Core/` holds `src/Core`'s tests alongside `Events/`, `Health/`, …).
- **Inside that folder, mirror the SUT's path** in its project. Do not invent folders that do not exist in the source namespace, and do not wrap the path in an extra layer folder: a `Core/` folder under a test project folder only mirrors a `Core/` layer folder of the SUT's project.
- **The namespace follows the folder**, with `Anarchy.Toolkit.Tests.<Kind>` as root:

  ```csharp
  namespace Anarchy.Toolkit.Tests.Unit.Core.Events.Domain;
  ```

  Because the folders split the project name on its dots, the namespace still reads `<Project>.<SUT path>`.

- **Resources a test needs embedded** (settings files, build metadata, text resources) are declared in `<Kind>.csproj` with an explicit `LogicalName` based on `$(AssemblyName)`, because every test now shares one assembly.
- **`InternalsVisibleTo`** in a `src/` project targets the test assembly name, `Anarchy.Toolkit.Tests.<Kind>` (e.g. `Anarchy.Toolkit.Tests.Unit`), for each kind that needs its internals.

### Test kinds

| Kind | Project | Runs | Anarchy target |
|---|---|---|---|
| Unit | `tests/Unit/Unit.csproj` | in-process, no infrastructure | `TestUnit` (`make test_unit`) |
| Integration | `tests/Integration/Integration.csproj` | against real local resources: tools such as Git and the .NET SDK, or Docker services ([PostgreSQL](https://www.postgresql.org/), [Moto](https://github.com/getmoto/moto) for AWS) | `TestIntegration` |
| End-to-end | `tests/EndToEnd/EndToEnd.csproj` | end-to-end through a hosted API or job, or a user-facing entry point (a CLI, a Makefile) | `TestEndToEnd` |

The Anarchy build discovers test projects by name (a project named after its kind is of that kind), so keep the naming exact. It runs a project only if the project has its own reference to a test runner package; see [What a test project declares](#what-a-test-project-declares). All suites of a kind run in one process, so tests must not rely on process-wide state another suite could change.

#### What a test project declares

A test project declares the runner **itself**. A runner it only gets through a project reference, such as the common test project, is not detected: the build skips the project with a warning, and the target succeeds without running its tests.

| Where | What |
|---|---|
| Each test project | `<OutputType>Exe</OutputType>`, `<IsTestProject>true</IsTestProject>`, a `PackageReference` to `xunit.v3`, and a reference to the common project |
| The common project (`tests/Common`) | `<IsTestProject>false</IsTestProject>` and the `Anarchy.Toolkit.Testing*` kits, which bring [AwesomeAssertions](https://awesomeassertions.org/) and [Moq](https://github.com/devlooped/moq) |

A minimal project created by hand, in a solution with [central package versions](https://learn.microsoft.com/nuget/consume-packages/central-package-management) and the target framework in `Directory.Build.props`:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <IsTestProject>true</IsTestProject>
    <IsPackable>false</IsPackable>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="..\Common\Common.csproj" />
    <PackageReference Include="xunit.v3" />
  </ItemGroup>
</Project>
```

`anarchy-toolkit bootstrap` and `anarchy-toolkit scaffold tests <kind>` generate projects like this one, which also pass while they are empty ([why, and when to remove the target that allows it](https://anarchy-io.github.io/anarchy-toolkit/guides/automation-builds.html#test-projects-without-tests)). The toolkit repository has no common project: there, `tests/Directory.Build.props` gives every test project the runner and the test kit.

#### Why three kinds, and one project per kind

- **Unit tests need no external resources**, so they run everywhere, including continuous delivery: `Pack` and
  `ContainerPublishAppArtifact` depend on `TestUnit`. A broken merge (two pull requests that pass alone but not together) is
  caught before a package or image ships, without Docker or a mock server on the delivery agent.
- **Integration and end-to-end tests validate against an environment**: the local one while developing
  (`make start`, the mock server) and the CI pipeline's for pull requests (`make pull_request`). Keeping them in their
  own kinds keeps them out of delivery, which never runs them.
- **One project per kind, not one test project per source project.** Test projects do not run in parallel with each
  other, and suites that start or reach external resources (even mocked ones, or containers) get much slower when
  split: each project pays its own build, start-up and fixtures. One project per kind lets xUnit run many async tests
  at the same time in one process and keeps the total runtime low.

This is the default, not a requirement:

- **Other names**: map them to a kind with `TestKindAliases` in `.fallout/parameters.json`, for example
  `"TestKindAliases": ["EndToEnd=Acceptance"]` makes `*.Tests.Acceptance` projects end-to-end tests.
- **Another discovery scheme**: override `IsTestProjectOfKind` (or the `Test*` targets) in `build/Build.cs`:

  ```csharp
  bool IStandardBuild.IsTestProjectOfKind(Project project, string kind) =>
      kind == IStandardBuild.TestKind.Unit
          ? project.Name.EndsWith(".UnitTests", StringComparison.Ordinal)
          : IStandardBuild.MatchesTestKind(project.Name, kind);
  ```

  Keep unit tests free of external resources, or delivery will need them too.

## Test naming rules

- Name the test type after its concrete subject under test (SUT), with the singular `Test` suffix: `UserService.cs` becomes `UserServiceTest.cs`.
- Keep the test file in the same relative folder as the SUT, with the namespace aligned to that folder.
- Use the exact SUT name. Do not shorten or rename path segments in the test tree.

```text
Correct:   UserServiceTest.cs
Incorrect: UserServiceTests.cs
```

### Partial test classes

When one test type is split across files, keep a single primary file and name the others after the same test type:

```text
UserControllerTest.cs
UserControllerTest.Create.cs
UserControllerTest.Read.cs
```

### Test methods

Name test methods after the observed behavior:

```csharp
Create_WhenUserHasNoRoles_AssignsDefaultRole()
```

This makes the scenario, condition and outcome visible in the test results without reading the implementation.

## Choosing the test level

Choose the lowest test level that gives confidence in the behavior. Unit tests are fast and focused; integration and end-to-end tests verify boundaries that mocks cannot prove.

### Unit tests

Services, models and entities that hold business rules are usually covered by unit tests only. This applies especially to `Core` code, where the goal is to verify decisions, transformations and validation without infrastructure.

When the SUT depends on another abstraction, mock it. Avoid configuring `Mock<T>` directly in individual tests unless there is a compelling local reason; prefer a reusable Mocker class (see [Shared test resources](#shared-test-resources)):

```csharp
public class DomainEventHandlerDispatcherTest : TestCaseBase
{
    private readonly Mock<IDomainEventHandler<DummyStateEntity>> _handler =
        DomainEventHandlerMocker.Mock<DummyStateEntity>(canHandle: false);

    [Fact]
    public async Task ProcessAsync_WhenNoHandlerMatches_ThrowsNoHandlersForEventException()
    {
        // Configure only the behavior this scenario needs, then assert the business result.
    }
}
```

When a business-rule class is an *input* to the SUT, create a real instance with a Fixture rather than a mock. Fixtures provide valid defaults and let the test override only the state that matters:

```csharp
var state = new DummyStateEntityFixture().Build(new {
    Status = "active"
});
```

### Integration tests

Classes that wrap external resources need integration tests: adapters around APIs, queues, databases, storage and other infrastructure, usually in the `Infrastructure` layer or above.

An integration test is structured like a unit test, but it reaches the real resource instead of a mock. Run those resources locally through Docker and use the shared helpers from the test kits (`Anarchy.Toolkit.Testing.Db.Postgres`, `Anarchy.Toolkit.Testing.Db.Oracle`, `Anarchy.Toolkit.Testing.Aws`) to start, prepare, clean up and query them consistently.

Mocks can still be used for dependencies outside the boundary under test, but do not mock the API, queue, database or other resource the integration test is meant to validate.

### End-to-end tests

APIs and jobs built on the toolkit are validated end-to-end in the `EndToEnd` test project. These tests exercise the hosted application and can verify several integrations together. They should validate externally observable behavior (an API response, a processed message, a completed job) rather than implementation details. End-to-end tests may target a deployed environment when the base URL comes from configuration, but the toolkit ships no helper for provisioning or discovering that environment.

## Test kits

The packable test kits under `src/Testing` are the toolkit's shared test helpers. Reuse them before adding local setup code. Choose kits by their dependency profile and how adopters use the resources, not by making one kit for every production project:

- `Testing` is the foundational test kit (`TestCaseBase`, `TestHelper`, common fixtures, in-memory telemetry, and small provider-neutral host-lifetime/HTTP-handler fakes).
- `Testing.Core` groups provider-neutral test resources for related `Core.*` contracts. It can depend on several lightweight Toolkit Core packages so an adopter using several Core features does not need a separate test-kit reference for each one.
- Provider- and framework-specific kits such as `Testing.Db.*`, `Testing.Aws`, `Testing.Kafka` and `Testing.Runtime.Web` remain opt-in. Their extra SDK or framework dependencies should not be pulled into Core-only tests.
- `Testing.Automation` holds the preset verification run (`PresetVerificationRun`) and its process-level helpers (fake Parameter Store, free ports, Lambda runner, health probing). It references no Toolkit package: it drives the `anarchy-toolkit` CLI and the generated solution as processes.

A kit's dependencies are restored into the project that references it. Reference test kits from test projects, not shipped application projects; then their test-only dependencies do not enter the application's published artifact. A modest number of extra Core dependencies in a test project can be a reasonable trade-off for fewer kits, but avoid bundling materially heavier optional provider dependencies.

See [ADR 0014](../decisions/0014-testing-kit-distribution.md) for the package-boundary trade-off.

### `TestCaseBase` (`Anarchy.Toolkit.Testing`)

Most unit and integration tests should inherit from `TestCaseBase`. It provides:

- `TestEnvironment()`: the test `IHostEnvironment`,
- `FixtureTelemetry`: a `TestTelemetry` for SUTs that need telemetry. Its `Telemetry` is an `AppTelemetry` whose logs and metrics are captured in memory.

Tests that read settings inherit from `TestCaseBase<TAppSettings>` instead, where `TAppSettings` is your own settings type implementing `IAppSettings` (the toolkit never ships a concrete one). It adds `TestSettings()`: a cached `TAppSettings` bound from the `appsettings.json` and `appsettings.Development.json` embedded in the assembly that declares `TAppSettings` (`<EmbeddedResource Include="appsettings*.json" />`). `TestHelper.TestSettings<TAppSettings>()` returns the same instance outside a `TestCaseBase`.

`FixtureTelemetry` is fully in memory, so its logs (`Logs`, with their properties and scopes) and metrics (`Metrics`) can be asserted when telemetry is the behavior under test; `services.AddTestTelemetry(FixtureTelemetry)` routes a container's telemetry to the same capture. Avoid asserting incidental logs or metrics in ordinary business-rule tests; assert the business result first.

```csharp
public class UserServiceTest : TestCaseBase
{
    [Fact]
    public void Activate_WhenUserIsPending_ReturnsActiveUser()
    {
        var sut = new UserService(FixtureTelemetry.Telemetry);

        var result = sut.Activate(new UserEntityFixture().Build());

        result.Should().NotBeNull();
    }
}
```

### `TestHelper` (`Anarchy.Toolkit.Testing`)

`TestHelper` provides random values and common setup utilities. Prefer it when a value must be unique or intentionally arbitrary, instead of hard-coding data unrelated to the scenario:

- `RandomId<T>()`, `RandomId<T>(min, max)` and `RandomId(prefix, suffix)` generate numeric or string identifiers.
- `TestHostEnvironment()` creates the standard Development host environment; its overload accepts an environment name, application name and content root for tests that exercise environment-specific behavior.
- `RandomBytes()` and `RandomMemoryStream()` create random binary input.
- `RandomEnum<TEnum>()` and `RandomBool()` provide random values for controlled variations.
- `RandomObject()` creates an anonymous object with varied values.
- `LowPrecisionNow()` provides a timestamp suitable for serialization-sensitive assertions.
- `WaitAsync(...)` and `OverrideProperty(...)` support asynchronous checks and exceptional setup cases.

Keep scenario-defining values explicit. For example, use `const long userId = 1001L` when the assertion depends on that id, and `TestHelper.RandomId<long>()` for a unique value whose exact content does not matter.

### `PostgresHelper` (`Anarchy.Toolkit.Testing.Db.Postgres`)

`PostgresHelper` creates PostgreSQL dependencies backed by the local database configured in the test settings of your settings type:

- `DbPolicyFixture<TAppSettings>()` creates a real `PostgresResilienceDbPolicy`,
- `DbUnitOfWorkFixture<TAppSettings>()` creates a real `PostgresDbUnitOfWork`.

Each also has an overload taking the settings instance directly.

Use them in database integration tests, so the concrete repository reaches PostgreSQL with the same connection configuration as the test environment. `SingletonPostgresHelper` shares a single policy across a test run, and `RegisterEnumTypeHandler<TEnum>()` wires up `[Description]`-based enum columns.

`OracleHelper` / `SingletonOracleHelper` (`Anarchy.Toolkit.Testing.Db.Oracle`) offer the same helpers for Oracle. Both delegate the provider-agnostic parts (enum type handlers, `TruncateTableAsync`, `ClearTableAsync`, options mapping) to `DbTestHelper` and `DbOptionsMapper` in `Anarchy.Toolkit.Testing.Db`.

### AWS helpers (`Anarchy.Toolkit.Testing.Aws`)

`SqsHelper<TAppSettings>`, `AwsMessageBrokerHelper` (constructed with an `IAwsAppSettings`) and `SqsMessageFixture` create, purge and read SNS/SQS resources on Moto (the `motoserver/moto` container of the Compose environment, on `http://localhost:4566`) and build `SQSEvent` payloads for message-driven tests.

### `RestApiTestCaseBase` (`Anarchy.Toolkit.Testing.Runtime.Web`)

REST API end-to-end tests should inherit from `RestApiTestCaseBase<TStartup, TAppSettings>`; the mock bearer token's issuer defaults to `AuthService.Host` from the test settings of `TAppSettings`. It supplies a hosted `HttpClient`, route helpers (`Get`, `Post`, `Put`, `Patch`), authorization-token setup, response parsing and status assertions, and tests the native ASP.NET Core pipeline (`TestEndpointNativeAsync(...)`, or `TestEndpointAsync(...)`).

For an explicit DI graph check, derive from `DependencyInjectionTestCaseBase<TEntryPoint>` and pass its `WebApplicationFactory<TEntryPoint>`. Pass `validateDependencyInjection: true` to enable both scope and build validation for the test; the default leaves the factory's validation settings unchanged.

APIs also deployed as AWS Lambda functions inherit from `AwsRestApiTestCaseBase<TStartup, TAppSettings>` (`Anarchy.Toolkit.Testing.Runtime.Web.Aws`) instead, which exercises both hosting models:

- `TestEndpointNativeAsync(...)` tests the native ASP.NET Core pipeline,
- `TestEndpointLambdaAsync(...)` tests the API Gateway-to-Lambda entry point,
- `TestEndpointAsync(...)` runs both paths and verifies equivalent deterministic responses.

Use the separate native and Lambda methods for responses with variable fields (timestamps, durations, generated ids). Use `TestEndpointAsync(...)` when both paths should return the same result.

### Mock server (`Anarchy.Toolkit.Runtime.Web.MockServer`, `Anarchy.Toolkit.Testing.MockServer`)

See the [Mock Server](https://anarchy-io.github.io/anarchy-toolkit/guides/mock-server.html) guide for choosing between expectations, middlewares and assertions, recording a real upstream and replacing a [MockServer](https://www.mock-server.com/) container.

When the application under integration or end-to-end test calls HTTP services you do not run, stand them in with the mock server instead of mocking the clients:

1. Add a runnable `*.MockServer` project whose `Program` calls `MockServerEntryPoint.RunAsync(args, …)`, plugging in any middlewares that compute answers from the request, and write MockServer-style JSON expectations (e.g. under `tests/mocks`).
2. Implement `IMockServerBuild` in the build and run `make test_integration_mocked EXPECTATIONS=tests/mocks` (or `test_end_to_end_mocked`): the server starts in the background, the tests get its address as `MOCKSERVER_URL`, and it stops afterwards. `make mock_server_start` / `mock_server_stop` keep one running across several runs.
3. In the tests, use a `MockServerFixture` (it connects to `MOCKSERVER_URL`, or spawns the server when tests run on their own) and assert what the application sent with `mock.Client.AssertReceivedAsync("POST", "/clients/{id}/users", times: 1)`.

To start or update expectations from a service's OpenAPI specification, run `make mock_server_sync_openapi SPEC=<file or URL> OUT=tests/mocks`: it only adds expectations for endpoints that have none, and lists endpoints that changed or disappeared for you to fix by hand. Review the generated bodies (taken from the specification's examples, or placeholders shaped like its schemas) before committing.

Reset the server (`ResetAsync`) at the start of tests that assert on received requests, and prefer runtime expectations (`AddExpectationAsync`) for scenario-specific answers, keeping the JSON files for the stable defaults.

## Shared test resources

Adopter-useful, provider-neutral test resources belong in the appropriate shared kit under `src/Testing`, even if the Toolkit currently uses them in only one test. Keep consumer-specific types and one-off probes local. Group related Core-layer resources in `Testing.Core`; retain separate infrastructure kits where doing so avoids importing an unrelated provider SDK. Resources used only by the tests of one package and not useful to adopters live at the root of that package's folder, next to the folders that mirror the source, grouped like this:

```text
tests/Unit/Core/Events/
├── Domain/...          ← tests, mirroring src
├── Dummy/              ← test-local stand-ins for consumer types (enums, entities, payloads)
├── Fixture/            ← builders of real instances (…Fixture)
├── Mock/               ← mocking-framework setups (…Mocker / …Mock)
└── TestHelpers/        ← other utilities (in-memory doubles, port helpers, test data)
```

### Dummies

The toolkit is generic, so tests often need a concrete type to instantiate generic code with, such as an enum with `[Description]` attributes or an `IEntity` implementation. Put those in `Dummy/` and prefix them with `Dummy` (`DummyTypeEvent`, `DummyStateEntity`).

### Fixtures

Use a fixture when it creates a real, usable instance of a concrete type. Name it after that type with the `Fixture` suffix and derive from `EntityFixtureBase<T>` when the type has several properties.

### Mocks

Use a mock resource when it configures or returns a mocking-framework substitute. Name it after the mocked abstraction with `Mocker` (or `Mock`, following the established name). A resource that builds the real SUT is a fixture, not a mock.

## Building entities with `EntityFixtureBase`

Use `EntityFixtureBase<T>` for repeatable defaults with focused overrides. A fixture provides a valid default object through `BuildDefaultFixture()`, so a test only supplies the values that matter to its scenario:

```csharp
public class UserEntityFixture : EntityFixtureBase<UserEntity>
{
    protected override UserEntity BuildDefaultFixture()
    {
        return new UserEntity {
            UserId = 1,
            ClientId = 2,
            IsActive = true
        };
    }
}
```

Call `Build()` without arguments when the default instance is enough, or pass an anonymous object to override selected properties:

```csharp
var user = new UserEntityFixture().Build(new { ClientId = 1001L });
```

By default, a `null` override keeps the fixture's default value. Pass `overrideWithNulls: true` only when the test explicitly needs a `null`:

```csharp
var withoutClient = new UserEntityFixture().Build(new { ClientId = (long?)null }, overrideWithNulls: true);
```

Use `BuildList(...)`, `ToJson(...)` and `ToJsonList(...)` when the scenario needs a collection or serialized data.

## Quick checklist

Before adding a test or shared test resource, check:

1. Is the test in the right kind's project (`tests/<Kind>/<Kind>.csproj`), under the folder path built from the tested project's name?
2. Do the test's folder and namespace mirror the SUT's path?
3. Is a concrete SUT test named `<SutName>Test`?
4. Is the test level appropriate for the SUT and its boundary?
5. Does a real-object builder use the `Fixture` suffix, a mocking setup `Mocker`/`Mock`, and a stand-in type the `Dummy` prefix?
6. Is an adopter-useful shared resource in a `src/Testing` kit chosen by layer and dependency profile, rather than duplicated or split into a package only because its production project differs?

## Opting out or adapting

| You want to... | Do this |
|---|---|
| Keep your project names (`*.Tests.Acceptance`, `*.Specs`) | Map them with `TestKindAliases` in `.fallout/parameters.json` (e.g. `["EndToEnd=Acceptance"]`), or override `IsTestProjectOfKind`. See [Anarchy automation builds](https://anarchy-io.github.io/anarchy-toolkit/guides/automation-builds.html#how-istandardbuild-finds-test-projects). |
| Keep one test project per production project | Fine: projects are matched by name segments, so `MyService.Tests.Unit` and `Other.Tests.Unit` both run in `TestUnit`. |
| Use xUnit v2 / [VSTest](https://github.com/microsoft/vstest) | The build's test targets run each project with its own runner. Keep the MTP runner out of [`global.json`](https://learn.microsoft.com/dotnet/core/tools/global-json), since `dotnet test` then only runs MTP projects, and note that the `Testing.*` kits require xUnit v3. |
| Use [NUnit](https://nunit.org/), [MSTest](https://learn.microsoft.com/dotnet/core/testing/unit-testing-mstest-intro), Moq-free mocks or another assertion library | The build doesn't care. Only the `Testing.*` kits assume [xUnit v3](https://xunit.net/), Moq (≥ 4.21) and AwesomeAssertions. |
| Use another tests folder | Set `TestsRoot` in `.fallout/parameters.json`. |

**What you lose by opting out:** the `Testing.*` kits' base classes (with another framework), and the per-level make targets when names can't be matched.
