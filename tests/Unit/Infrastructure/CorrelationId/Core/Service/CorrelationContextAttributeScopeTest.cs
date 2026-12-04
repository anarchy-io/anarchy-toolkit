using Anarchy.Toolkit.Infrastructure.CorrelationId.Core.Entity;
using Anarchy.Toolkit.Infrastructure.CorrelationId.Core.Service;
using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace Anarchy.Toolkit.Tests.Unit.Infrastructure.CorrelationId.Core.Service;

public class CorrelationContextAttributeScopeTest
{
    [Fact]
    public void CorrelationIdOptions_AttributeNamesDefaultToThePropertyNames_WithNoAliases()
    {
        var options = new CorrelationIdOptions();

        options.CorrelationIdAttributeName.Should().Be(options.CorrelationIdPropertyName).And.Be("CorrelationId");
        options.AttemptIdAttributeName.Should().Be(options.AttemptIdPropertyName).And.Be("AttemptId");
        options.CorrelationIdAttributeAliases.Should().BeEmpty();
        options.AttemptIdAttributeAliases.Should().BeEmpty();
    }

    [Fact]
    public void BeginScopeFromAttributes_ReadsThePrimaryNameBeforeAliases()
    {
        var options = new CorrelationIdOptions
        {
            CorrelationIdAttributeName = "corr",
            CorrelationIdAttributeAliases = ["Acme-CorrelationId"],
            AttemptIdAttributeName = "attempt"
        };
        var attributes = new Dictionary<string, string>
        {
            ["corr"] = "primary",
            ["Acme-CorrelationId"] = "alias",
            ["attempt"] = "attempt-1"
        };

        try
        {
            using (CorrelationContext.BeginScopeFromAttributes(NullLogger.Instance, attributes, options))
            {
                CorrelationContext.CorrelationId.Should().Be("primary");
                CorrelationContext.AttemptId.Should().Be("attempt-1");
            }
        }
        finally
        {
            CorrelationContext.SetCorrelationValues(null, null);
        }
    }

    [Fact]
    public void BeginScopeFromAttributes_UsesTheFirstNonEmptyAlias()
    {
        var options = new CorrelationIdOptions
        {
            CorrelationIdAttributeAliases = ["first", "second"],
            AttemptIdAttributeAliases = ["attempt-alias"]
        };
        var attributes = new Dictionary<string, string>
        {
            ["CorrelationId"] = "",
            ["first"] = "",
            ["second"] = "from-second",
            ["attempt-alias"] = "from-alias"
        };

        try
        {
            using (CorrelationContext.BeginScopeFromAttributes(NullLogger.Instance, attributes, options))
            {
                CorrelationContext.CorrelationId.Should().Be("from-second");
                CorrelationContext.AttemptId.Should().Be("from-alias");
            }
        }
        finally
        {
            CorrelationContext.SetCorrelationValues(null, null);
        }
    }

    [Fact]
    public void BeginScopeFromAttributes_WhenAttributesAreMissing_FallsBackToTheCurrentContext()
    {
        CorrelationContext.SetCorrelationValues("ambient-correlation", "ambient-attempt");

        try
        {
            using (CorrelationContext.BeginScopeFromAttributes(NullLogger.Instance, new Dictionary<string, string>(),
                       new CorrelationIdOptions()))
            {
                CorrelationContext.CorrelationId.Should().Be("ambient-correlation");
                CorrelationContext.AttemptId.Should().Be("ambient-attempt");
            }
        }
        finally
        {
            CorrelationContext.SetCorrelationValues(null, null);
        }
    }

    [Fact]
    public void BeginScopeFromAttributes_WhenNothingIsAvailable_GeneratesNewIdsWithoutThrowing()
    {
        CorrelationContext.SetCorrelationValues(null, null);

        try
        {
            using (CorrelationContext.BeginScopeFromAttributes(NullLogger.Instance, new Dictionary<string, string>(),
                       new CorrelationIdOptions()))
            {
                Guid.TryParse(CorrelationContext.CorrelationId, out _).Should().BeTrue();
                Guid.TryParse(CorrelationContext.AttemptId, out _).Should().BeTrue();
            }

            CorrelationContext.CorrelationId.Should().BeNull();
        }
        finally
        {
            CorrelationContext.SetCorrelationValues(null, null);
        }
    }
}
