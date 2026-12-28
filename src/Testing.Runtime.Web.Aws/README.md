# Anarchy.Toolkit.Testing.Runtime.Web.Aws

> Part of [Anarchy I/O Toolkit](https://anarchy-io.github.io/anarchy-toolkit/overview/), a .NET developer platform · **Pillar:** [Infrastructure](https://anarchy-io.github.io/anarchy-toolkit/overview/#the-three-pillars) · **Layer:** Testing kit · [Package catalog](https://anarchy-io.github.io/anarchy-toolkit/packages/)

Test helpers for REST APIs deployed both natively and as AWS Lambda functions.

```bash
dotnet add package Anarchy.Toolkit.Testing.Runtime.Web.Aws
```

- Derive from `AwsRestApiTestCaseBase<TStartup, TAppSettings>`: `TestEndpointAsync` runs the native and Lambda pipelines and compares them; `TestEndpointLambdaAsync` runs the Lambda pipeline only.
- `TestableLambdaEntrypoint` hosts the Lambda pipeline in the Development environment.
- `ToApiGatewayProxyRequestAsync`, `ToApiGatewayHttpApiV2ProxyRequestAsync` and `ToApplicationLoadBalancerRequestAsync` convert an `HttpRequestMessage`; `response.Should().HaveStatusCodeOrDump(...)` asserts API Gateway responses.
- For an `AwsWebAppMultiTriggerEntryPointBase`, `entryPoint.InvokeAsync(request, LambdaTrigger.HttpApiV2)` calls the handler of a trigger and returns a `LambdaHttpResponse`, and `TestEndpointLambdaAsync(entryPoint, trigger, request, status, assertions)` asserts it like the REST path.
- The public translators, `InvokeAsync` and `TestEndpointAsync` read the body as text (`IsBase64Encoded` is always
  `false`); the translators and `InvokeAsync` also make a relative `RequestUri` absolute on the request, and
  `TestEndpointAsync` sends the body to both pipelines as UTF-8 `application/json`.
- Opt into lossless requests (body bytes kept, non-UTF-8 bodies base64 encoded, request not mutated) with
  `InvokeEnrichedAsync` or `TestEndpointPreservingPayloadAsync`.
- `InvokeEnrichedAsync` also returns ordered multi-value headers, the HTTP API v2 cookie collection, the Lambda base64
  flag and decoded bytes. `Response` retains the `InvokeAsync` header view and raw body.

## When to use it

Use this package for APIs that ship an `AwsWebAppEntryPointBase` or `AwsWebAppMultiTriggerEntryPointBase` handler. APIs without a Lambda entry point use `Anarchy.Toolkit.Testing.Runtime.Web`.

## How to use it

```csharp
public class OrdersApiTest(WebApplicationFactory<Startup> factory)
    : AwsRestApiTestCaseBase<Startup, AppSettings>(new TestableLambdaEntrypoint<Startup>(), factory, ["orders:read"]);
```

See the [package catalog](https://anarchy-io.github.io/anarchy-toolkit/packages/) and [toolkit overview](https://anarchy-io.github.io/anarchy-toolkit/overview/).

## Releases

See the [release notes](RELEASE-NOTES.md) for the complete release history.
