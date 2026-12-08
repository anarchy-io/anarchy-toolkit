# Anarchy.Toolkit.Testing.Kafka

> Part of [Anarchy I/O Toolkit](https://anarchy-io.github.io/anarchy-toolkit/overview/) · **Pillar:** Infrastructure · **Layer:** Testing · [Package catalog](https://anarchy-io.github.io/anarchy-toolkit/packages/)

Helpers for testing `Infrastructure.Messaging.Kafka`: `KafkaMessageFixture.FromOutbound` makes a consumed record without a broker, `KafkaProducerMocker` records producer attempts and configures outcomes for unit tests, while `KafkaTestConsumer` reads a real Kafka-compatible broker from the beginning of a specified partition.

```bash
dotnet add <TestProject>.csproj package Anarchy.Toolkit.Testing.Kafka
```

## Unit-test producer calls

`KafkaProducerMocker` is Moq-based and records the topic, message and cancellation token passed to `IProducer<string, string>.ProduceAsync`. The package brings Moq for this API. Its default response is a successful empty delivery result; an optional callback can capture more data, return a failure or cancellation, or supply a result. It never connects to Kafka and does not prove delivery:

```csharp
using Anarchy.Toolkit.Testing.Kafka.Mock.MessageBroker;
using Confluent.Kafka;

var producer = new KafkaProducerMocker();
await producer.Mock.Object.ProduceAsync(
    "orders",
    new Message<string, string> { Key = "order-42", Value = "payload" },
    TestContext.Current.CancellationToken);
var attempt = producer.ProducedRecords.Single();
```

```csharp
using Anarchy.Toolkit.Testing.Kafka.Helpers.MessageBroker;
using Confluent.Kafka;

// Create a unique topic and publish before reading. Supply your test broker configuration.
using var consumer = new KafkaTestConsumer(new ConsumerConfig {
    BootstrapServers = "localhost:9092", GroupId = Guid.NewGuid().ToString(),
    EnableAutoCommit = false
}, topic);
using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
var message = consumer.Read(timeout.Token);
```

The helper does not provision or clean up topics, explicitly commit offsets, or start a broker. Disable auto commit, use isolated topics and configure the broker separately. A fixture is useful for unit tests but is not a substitute for a real-broker integration test.

## Releases

See the [release notes](RELEASE-NOTES.md) for the complete release history.
