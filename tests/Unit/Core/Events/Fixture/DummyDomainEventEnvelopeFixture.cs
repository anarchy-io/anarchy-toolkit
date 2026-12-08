using Anarchy.Toolkit.Core.Events.Envelopes;
using Anarchy.Toolkit.Core.Extensions.System;
using Anarchy.Toolkit.Testing.Core.Events.Fixture;
using Anarchy.Toolkit.Testing.Helpers.Tests;
using Anarchy.Toolkit.Tests.Unit.Core.Events.Dummy;

namespace Anarchy.Toolkit.Tests.Unit.Core.Events.Fixture;

public static class DummyDomainEventEnvelopeFixture
{
    public static DomainEventEnvelope CreateForReadyOrder(string? aggregateId = null)
    {
        return new DomainEventEnvelopeFixture().Build(
            DummyTypeAggregate.DummyOrder.ToDescription(),
            aggregateId ?? TestHelper.RandomId("Test.AggregateId"),
            DummyTypeEvent.DummyOrderReady.ToDescription(),
            new DummyEventPayload
            {
                Status = TestHelper.RandomId("Test.Status"),
                Number = TestHelper.RandomId<long>(),
                LastModificationTime = TestHelper.LowPrecisionNow()
            },
            TestHelper.LowPrecisionNow());
    }
}
