# Anarchy.Toolkit.Testing.Aws

> Part of [Anarchy I/O Toolkit](https://anarchy-io.github.io/anarchy-toolkit/overview/), a .NET developer platform · **Pillar:** [Infrastructure](https://anarchy-io.github.io/anarchy-toolkit/overview/#the-three-pillars) · **Layer:** Testing kit · [Package catalog](https://anarchy-io.github.io/anarchy-toolkit/packages/)

AWS messaging helpers for SNS/SQS integration tests, typically against [Moto](https://github.com/getmoto/moto).

```bash
dotnet add package Anarchy.Toolkit.Testing.Aws
```

- Use the Moq-based `SqsClientMocker` and `SnsClientMocker` for unit tests that need captured SDK requests and configurable outcomes without contacting AWS or Moto.
- Use `SqsHelper` and `AwsMessageBrokerHelper` to work with real test queues and messaging resources.
- `SqsMessageFixture` builds SQS messages, including gzip/zlib-compressed payloads.
- `LambdaContextFixture` is an `ILambdaContext` to pass to Lambda handlers under test.
- Supply a suitable AWS or Moto endpoint and resources for your integration tests.

## Unit-test AWS request mapping

`SqsClientMocker` and `SnsClientMocker` expose loose Moq clients, capture single and batch request attempts, and accept callbacks for configuring response, failure or cancellation. Their defaults return successful SDK response objects without contacting AWS:

```csharp
using Amazon.SQS.Model;
using Anarchy.Toolkit.Testing.Aws.Mock.MessageBroker;

const string queueUrl = "https://example.test/queue";
var client = new SqsClientMocker();
await client.Mock.Object.SendMessageAsync(
    new SendMessageRequest { QueueUrl = queueUrl, MessageBody = "payload" },
    TestContext.Current.CancellationToken);
var request = client.SendRequests.Single();
```

Captured requests establish what the unit under test attempted to send, not that AWS accepted or delivered it. Use Moto or a test AWS account for those integration guarantees.

## When to use it

Use the client mockers for isolated unit tests of AWS publisher request mapping, then use the real helpers to exercise publishing or message processing against a controlled AWS-compatible environment. The mockers capture attempts and permit response, failure and cancellation callbacks; they do not prove delivery. The package does not start Moto or provision infrastructure automatically for the whole test suite.

## How to use it

1. Start a Moto container (the toolkit's Compose environment runs `motoserver/moto` on `http://localhost:4566`) or configure a separate test AWS account and supply an application settings object implementing `IAwsAppSettings`.
2. Construct `AwsMessageBrokerHelper` with those settings, and optionally an `AppTelemetry` (for example `FixtureTelemetry.Telemetry`) to receive its progress logs. Use its queue/topic preparation methods and, when needed, subscribe a queue to a topic before exercising the code under test.
3. Receive and assert messages with the helper; use `SqsMessageFixture` when testing a Lambda handler with a constructed `SQSEvent`, including compressed bodies.
4. Dispose the helper and clean up test resources. Use unique names or isolate tests that purge queues, and never point destructive cleanup at production resources.

The generic `SqsHelper<TAppSettings>` can use the test settings of your settings type; see the [testing guide](https://anarchy-io.github.io/anarchy-toolkit/conventions/testing.html) for details. `PrepareTopicAsync` deletes and recreates an existing topic, so isolate resource names carefully.

When upgrading to 6.x, configure `Aws.EndpointSqs` for `AwsMessageBrokerHelper`; it no longer uses `Aws.EndpointSns`
for SQS. `SqsHelper<TAppSettings>` matches the exact queue name and can reuse a cached URL on repeated calls, so
start a fresh fixture process for tests that recreate a queue at a different URL. `SqsMessageFixture` emits the
lowercase MD5 of the UTF-8 body, matching SQS.

See [Infrastructure.Messaging.Aws](https://www.nuget.org/packages/Anarchy.Toolkit.Infrastructure.Messaging.Aws), the [testing conventions](https://anarchy-io.github.io/anarchy-toolkit/conventions/testing.html) and the [toolkit overview](https://anarchy-io.github.io/anarchy-toolkit/overview/).

## Releases

See the [release notes](RELEASE-NOTES.md) for the complete release history.
