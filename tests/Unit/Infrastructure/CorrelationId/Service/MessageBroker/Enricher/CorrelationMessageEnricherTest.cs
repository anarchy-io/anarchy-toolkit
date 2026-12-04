using Anarchy.Toolkit.Core.Messaging.Abstractions.Entity.MessageBroker;
using Anarchy.Toolkit.Core.Messaging.Abstractions.Service.MessageBroker;
using Anarchy.Toolkit.Infrastructure.CorrelationId.Core.Entity;
using Anarchy.Toolkit.Infrastructure.CorrelationId.Core.Service;
using Anarchy.Toolkit.Infrastructure.CorrelationId.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Infrastructure.CorrelationId.Service.MessageBroker.Enricher;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace Anarchy.Toolkit.Tests.Unit.Infrastructure.CorrelationId.Service.MessageBroker.Enricher;

public class CorrelationMessageEnricherTest
{
    [Fact]
    public void Enrich_WritesTheAmbientIdsUnderTheAttributeNames_NotTheHeaderOrPropertyNames()
    {
        var options = new CorrelationIdOptions
        {
            CorrelationIdAttributeName = "Acme-CorrelationId",
            AttemptIdAttributeName = "Acme-AttemptId"
        };
        CorrelationContext.SetCorrelationValues("correlation", "attempt");

        try
        {
            var result = new CorrelationMessageEnricher(options).Enrich(new OutboundMessage("id", "orders", "body"));

            result.Attributes.Should().BeEquivalentTo(new Dictionary<string, string>
            {
                ["Acme-CorrelationId"] = "correlation",
                ["Acme-AttemptId"] = "attempt"
            });
        }
        finally
        {
            CorrelationContext.SetCorrelationValues(null, null);
        }
    }

    [Fact]
    public void Enrich_KeepsCallerAttributes_AndSkipsMissingAmbientValues()
    {
        CorrelationContext.SetCorrelationValues(null, "attempt");

        try
        {
            var message = new OutboundMessage("id", "orders", "body",
                attributes: new Dictionary<string, string> { ["AttemptId"] = "caller" });

            var result = new CorrelationMessageEnricher(new CorrelationIdOptions()).Enrich(message);

            result.Attributes.Should().BeEquivalentTo(new Dictionary<string, string> { ["AttemptId"] = "caller" });
        }
        finally
        {
            CorrelationContext.SetCorrelationValues(null, null);
        }
    }

    [Fact]
    public void AddCorrelationMessageEnricher_IsIdempotent()
    {
        var services = new ServiceCollection();
        services.Should().NotContain(d => d.ServiceType == typeof(IOutboundMessageEnricher));

        services.AddCorrelationMessageEnricher().AddCorrelationMessageEnricher();

        using var provider = services.BuildServiceProvider();
        provider.GetServices<IOutboundMessageEnricher>().Should().ContainSingle()
            .Which.Should().BeOfType<CorrelationMessageEnricher>();
    }
}
