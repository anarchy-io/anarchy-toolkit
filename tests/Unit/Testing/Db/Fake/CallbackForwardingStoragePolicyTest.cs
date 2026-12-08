using Anarchy.Toolkit.Core.Persistence.Abstractions.Entity.Storage;
using Anarchy.Toolkit.Core.Persistence.Abstractions.ValueSet.Storage.Database;
using Anarchy.Toolkit.Testing.Db.Fake;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Db.Fake;

public sealed class CallbackForwardingStoragePolicyTest
{
    [Fact]
    public async Task ExecuteAsync_ForwardsTheSuppliedEnvelopeAndCancellationToken()
    {
        var envelope = new TestEnvelope(42, DataStorageInstanceType.Writer, "connection-1", DateTimeOffset.UtcNow);
        var policy = new CallbackForwardingStoragePolicy<int>(envelope);
        var cancellationToken = new CancellationToken(canceled: true);
        StorageConnectionEnvelopeBase<int>? capturedEnvelope = null;
        CancellationToken? capturedToken = null;

        var result = await policy.ExecuteAsync((storage, token) => {
            capturedEnvelope = storage;
            capturedToken = token;
            return Task.FromResult(storage.DataStorageConnection);
        }, operationName: "read_test_value", cancellationToken: cancellationToken);

        result.Should().Be(42);
        capturedEnvelope.Should().BeSameAs(envelope);
        capturedToken.Should().Be(cancellationToken);
    }

    [Fact]
    public async Task ExecuteAsync_PropagatesCallbackFailureWithoutTranslation()
    {
        var policy = new CallbackForwardingStoragePolicy<int>(
            new TestEnvelope(42, DataStorageInstanceType.Reader, "connection-1", DateTimeOffset.UtcNow));
        var failure = new InvalidOperationException("callback failed");

        var action = () => policy.ExecuteAsync<int>((_, _) => Task.FromException<int>(failure));

        (await action.Should().ThrowAsync<InvalidOperationException>()).Which.Should().BeSameAs(failure);
    }

    private sealed record TestEnvelope(
        int DataStorageConnection,
        DataStorageInstanceType InstanceType,
        string ConnectionId,
        DateTimeOffset StartDate)
        : StorageConnectionEnvelopeBase<int>(DataStorageConnection, InstanceType, ConnectionId, StartDate);
}
