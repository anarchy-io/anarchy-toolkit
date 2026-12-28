# Anarchy.Toolkit.Bootstrap.Aws

> Part of [Anarchy I/O Toolkit](https://anarchy-io.github.io/anarchy-toolkit/overview/), a .NET developer platform · **Pillar:** [Infrastructure](https://anarchy-io.github.io/anarchy-toolkit/overview/#the-three-pillars) · **Layer:** Bootstrap · [Package catalog](https://anarchy-io.github.io/anarchy-toolkit/packages/)

Opt-in AWS configuration for toolkit applications: AWS settings, KMS secret management, Secrets Manager values, the SSM Parameter Store and the X-Ray trace id context.

```bash
dotnet add package Anarchy.Toolkit.Bootstrap.Aws
```

- `IAwsAppSettings`/`AwsSettings` bind the `Aws` settings section.
- `ModuleAwsSecretManagement` decrypts secrets with AWS KMS in remote environments; pass it to `ModuleLibBootstrap.WithSecretManagement`.
- `IHostEnvironment.GetAwsSecretValue` reads AWS Secrets Manager remotely; `AddAwsSystemsManagerParameterStore` adds the SSM Parameter Store as a configuration source.
- `AmazonRequestContext`/`IAmazonRequestContext` (`ModuleAwsRequestContext`) expose the X-Ray trace id of the current request.

## When to use it

Use this package only in applications that run on AWS. `Anarchy.Toolkit.Bootstrap` stays provider-neutral: without this package no AWS SDK is referenced and no remote secret service is registered.

## How to use it

```csharp
services.UseModule(
    new ModuleLibBootstrap<ModuleAppSettings, AppSettings>()
        .WithSecretManagement(new ModuleAwsSecretManagement()),
    configuration, environment);
```

`ModuleAwsSecretsManager` registers AWS Secrets Manager as the `ISecretManagementService` (`SecretsManagerSecretService`: the value passed to `DecryptStringAsync` is the secret name or ARN, cached per instance), next to the KMS-based `ModuleAwsSecretManagement`. Both add their services and AWS clients (`IAmazonSecretsManager`, `IAmazonKeyManagementService`, created from the default AWS credential and region chain) with `TryAdd`: register a client of your own (with a region or a service URL) or another `ISecretManagementService` before the module and it is kept. `ModuleAwsSecretManagement` uses the in-memory secret service in local environments.

On the concrete `SecretsManagerSecretService`, use `DecryptStringWithCancellationAsync` to propagate caller
cancellation as `OperationCanceledException`. `DecryptStringAsync` still wraps it in `SecretRetrievalException`.
Both methods use the same cache.

Register explicit SSM paths in precedence order (later paths override earlier ones):

```csharp
using Anarchy.Toolkit.Bootstrap.Aws.Extensions.Microsoft.Extensions.Configuration;

builder.Configuration.AddAwsSystemsManagerParameterStore(
    builder.Environment,
    new[] { "/application/shared", "/application/${env:DEPLOYMENT_STAGE}" },
    optional: true,
    reloadAfter: TimeSpan.FromMinutes(5));
```

The explicit-path overload does nothing locally. In remote environments it expands `${env:NAME}` from environment
variables; a missing, empty or whitespace value skips that entire path when `optional` is true, or throws
`MissingEnvironmentVariableException` otherwise. `optional` and `reloadAfter` are passed to each SSM source. It neither
derives a path nor implicitly reads or writes `PARAMETER_STORE_CONFIGURATION_PATH`. The existing single-prefix overload retains
its original behavior, including that environment variable.

See the [package catalog](https://anarchy-io.github.io/anarchy-toolkit/packages/) and [toolkit overview](https://anarchy-io.github.io/anarchy-toolkit/overview/).

## Releases

See the [release notes](RELEASE-NOTES.md) for the complete release history.
