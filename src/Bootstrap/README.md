# Anarchy.Toolkit.Bootstrap

> Part of [Anarchy I/O Toolkit](https://anarchy-io.github.io/anarchy-toolkit/overview/), a .NET developer platform · **Pillar:** [Infrastructure](https://anarchy-io.github.io/anarchy-toolkit/overview/#the-three-pillars) · **Layer:** Bootstrap · [Package catalog](https://anarchy-io.github.io/anarchy-toolkit/packages/)

Application settings, secrets and provider-neutral telemetry bootstrap for toolkit-based services.

```bash
dotnet add package Anarchy.Toolkit.Bootstrap
```

- Implement the settings capability interfaces your application needs, then bind and expose them with a `ModuleAppSettingsBase<TAppSettings>` subclass.
- Use `ModuleLibConfiguration<TAppSettingsDiModule, TAppSettings>` to register settings, telemetry, correlation context and secrets together.
- `ModuleTelemetry` registers the toolkit telemetry (`AppTelemetry`, `ICoreTelemetry`, `IMetricRecorder`), the correlation context and `IApplicationContext`. It adds no sink: logs go to the host's logging providers, and registrations the host made are kept. Pass a `ModuleTelemetryBase` (`new ModuleTelemetry(new CompanyTelemetryModule())`) to register the company's logging and metrics as a module.
- **Building blocks.** The two registrations the modules make on their own are public: `AddLocalSecretManagementFallback(environment)` (the in-memory secret service in local environments, from `ModuleLibConfiguration`) and `AddApplicationContext()` (from `ModuleTelemetry`).
- Choose configuration sources in the application, such as the AWS Systems Manager Parameter Store from `Anarchy.Toolkit.Bootstrap.Aws`. Secret services include cached and in-memory implementations; remote ones (e.g. AWS KMS) are opted into with `ModuleLibConfiguration.WithSecretManagement`.

## When to use it

Use this package at the composition boundary of a service that needs typed settings, secret access and the shared `AppTelemetry`. Application code owns its settings type, logging providers and configuration sources; the package does not prescribe a configuration file or automatically provision AWS resources.

## How to use it

1. Define an application settings type implementing `IAppSettings` and whichever capability interfaces the application consumes, such as `IAuthServiceAppSettings` or `IPostgresAppSettings`.
2. Derive a settings module from `ModuleAppSettingsBase<TAppSettings>`. Override `RegisterAdditionalTypesForSettings` to expose the same settings instance through the capability interfaces your services request.
3. Register `ModuleLibConfiguration<TAppSettingsDiModule, TAppSettings>` using `UseModule`. Configure logging providers, a metric recorder or an `ICoreTelemetry` in the host, or pass them as a `ModuleTelemetryBase` through `new ModuleLibConfiguration<…>(new ModuleTelemetry(…))`.
4. Choose configuration sources and secret providers in the host. Keep credentials outside committed configuration. For AWS sources and KMS secrets, add `Anarchy.Toolkit.Bootstrap.Aws` and call `.WithSecretManagement(new ModuleAwsSecretManagement())` on the `ModuleLibConfiguration`, granting the AWS permissions it needs.

The [sample API settings module](https://github.com/anarchy-io/anarchy-toolkit/blob/main/samples/Samples.Api/Composition/DependencyInjection/ModuleAppSettings.cs) and [startup](https://github.com/anarchy-io/anarchy-toolkit/blob/main/samples/Samples.Api/Composition/SampleApiStartup.cs) show the wiring end to end.

### Local and remote environments

`IHostEnvironment.IsLocal()` recognizes `Development` and `Local`, case-insensitively, by default. `IsRemote()` is
its complement: Testing, Acceptance, Staging, Production, unknown names and missing names are remote. This is a
breaking behavior change for custom names that were previously considered local. To opt in another local name,
configure the policy before any local or remote classification:

```csharp
using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration;

var options = new AppEnvironmentOptions();
options.LocalEnvironments.Add("Workstation");
AppEnvironments.Configure(options);
```

The options are copied into an immutable snapshot. The first configuration establishes the policy, or the first
classification freezes the defaults if it happens earlier. Equivalent sets (ignoring case and order) are no-ops;
a conflicting configuration throws `AppEnvironmentsAlreadyEvaluatedException` (an `InvalidStateException`). There is
no reset. Configure at process startup, before any host or library classifies an environment. Do not mutate the
options while `Configure` or `Attach` is running.

Several hosts in one process (for example `WebApplicationFactory` tests) can classify differently by attaching
options to one host's environment instance; `IsLocal()`/`IsRemote()` read the attached options first, then the
process-wide policy:

```csharp
AppEnvironments.Attach(builder.Environment, options);
```

Attaching equivalent options again is a no-op. Different options replace the attached ones until that environment is
first classified, and throw `AppEnvironmentsAlreadyEvaluatedException` afterwards; an environment already classified
through the process-wide policy accepts only options equivalent to it. Attach before the host builds its
configuration, since configuration sources (such as SSM in `Bootstrap.Aws`) already classify the environment.
Null or blank names throw `EmptyArgumentException`. `Development` is always local, even if removed from the options,
so `IsLocal()` is never false while `IsDevelopment()` is true.

Downstream effects for a custom environment name that is not opted in (now remote):

- `Anarchy.Toolkit.Runtime.Web` uses the remote authentication instead of accepting unsigned local JWTs, and does not
  show the developer exception page.
- `Anarchy.Toolkit.Runtime.Web.Swagger` uses the remote base URI and its UI environment selector changes accordingly.
- `Anarchy.Toolkit.Bootstrap.Aws` loads settings from SSM Parameter Store.

The framework's `IsDevelopment()` remains separate: `Local` and custom local names do not enable features guarded by
`IsDevelopment()` (such as development-only middleware or host validation).

See the [observability guide](https://anarchy-io.github.io/anarchy-toolkit/guides/observability.html) and [toolkit overview](https://anarchy-io.github.io/anarchy-toolkit/overview/).

## Releases

See the [release notes](RELEASE-NOTES.md) for the complete release history.
