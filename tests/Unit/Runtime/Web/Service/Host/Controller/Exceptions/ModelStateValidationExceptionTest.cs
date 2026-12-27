using Anarchy.Toolkit.Runtime.Web.Service.Host.Controller.Exceptions;
using AwesomeAssertions;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Anarchy.Toolkit.Tests.Unit.Runtime.Web.Service.Host.Controller.Exceptions;

public class ModelStateValidationExceptionTest
{
    [Fact]
    public void ToString_WithCollectionProperties_PrintsOnlyTheirCount()
    {
        var text = Describe(new {
            Tokens = new[] { "secret-1", "secret-2" },
            Lazy = new[] { "secret-3", "secret-4", "secret-5" }.Where(item => item.Length > 0),
            Map = new Dictionary<string, string> { ["secret-key"] = "secret-value" }
        });

        text.Should().Contain("↳ Tokens: <redacted collection, 2 item(s)>")
            .And.Contain("↳ Lazy: <redacted collection, 3 item(s)>")
            .And.Contain("↳ Map: <redacted collection, 1 item(s)>")
            .And.NotContain("secret-");
    }

    [Fact]
    public void ToString_WithAnEmptyCollection_PrintsZeroItems()
    {
        Describe(new { Tokens = Array.Empty<string>() })
            .Should().Contain("↳ Tokens: <redacted collection, 0 item(s)>");
    }

    [Fact]
    public void ToString_WithScalarProperties_PrintsTheirValuesAndTheValidationMessages()
    {
        Describe(new { Name = "Alice", Age = 42, Email = (string?)null })
            .Should().Contain("↳ Name: Alice")
            .And.Contain("↳ Age: 42")
            .And.Contain("↳ Email: <null>")
            .And.Contain("↳ Field: is required");
    }

    private static string Describe(object model)
    {
        var modelState = new ModelStateDictionary();
        modelState.AddModelError("Field", "is required");

        return new ModelStateValidationException(modelState, model).ToString();
    }

    [Fact]
    public void ToString_WhenTheModelIsACollection_PrintsItsCountWithoutItems()
    {
        var modelState = new ModelStateDictionary();
        modelState.AddModelError("[0]", "Invalid item");

        var text = new ModelStateValidationException(modelState, new List<string> { "secret-item" }).ToString();

        text.Should().Contain("↳ Count: 1").And.NotContain("secret-item");
    }
}
