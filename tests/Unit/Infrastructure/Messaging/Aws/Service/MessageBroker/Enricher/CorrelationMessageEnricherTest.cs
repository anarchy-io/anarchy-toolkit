using Anarchy.Toolkit.Core.Messaging.Abstractions.Entity.MessageBroker;
using Anarchy.Toolkit.Core.Messaging.Abstractions.Service.MessageBroker;
using Anarchy.Toolkit.Infrastructure.CorrelationId.Core.Entity;
using Anarchy.Toolkit.Infrastructure.CorrelationId.Core.Service;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Service.MessageBroker.Enricher;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace Anarchy.Toolkit.Tests.Unit.Infrastructure.Messaging.Aws.Service.MessageBroker.Enricher;

public class CorrelationMessageEnricherTest
{
    [Fact]
    public void Enrich_WritesTheAmbientIdsUnderTheAttributeNames_NotTheHeaderOrPropertyNames()
    {
        var options = new CorrelationIdOptions {
            CorrelationIdAttributeName = "Coolblue-CorrelationId",
            AttemptIdAttributeName = "Coolblue-AttemptId"
        };
        CorrelationContext.SetCorrelationValues("correlation", "attempt");

        try
        {
            var result = new CorrelationMessageEnricher(options).Enrich(new OutboundMessage("id", "orders", "body"));

            result.Attributes.Should().BeEquivalentTo(new Dictionary<string, string> {
                ["Coolblue-CorrelationId"] = "correlation",
                ["Coolblue-AttemptId"] = "attempt"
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
    public void Enrichers_AreNotRegisteredByDefault_AndAddCorrelationMessageEnricherIsIdempotent()
    {
        var services = new ServiceCollection();
        services.AddSqsMessageBroker(new("eu-west-1", "123456789012"));
        services.Should().NotContain(d => d.ServiceType == typeof(IOutboundMessageEnricher));

        services.AddCorrelationMessageEnricher().AddCorrelationMessageEnricher();

        using var provider = services.BuildServiceProvider();
        provider.GetServices<IOutboundMessageEnricher>().Should().ContainSingle()
            .Which.Should().BeOfType<CorrelationMessageEnricher>();
    }
}
