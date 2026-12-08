using Anarchy.Toolkit.Samples.Api.Composition;
using Anarchy.Toolkit.Testing.Runtime.Web;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Anarchy.Toolkit.Samples.Testing.Api;

/// <summary>Validates that the sample API's registered services can be built and resolved.</summary>
public class SampleApiDependencyInjectionTest(WebApplicationFactory<SampleApiStartup> factory)
    : DependencyInjectionTestCaseBase<SampleApiStartup>(factory, validateDependencyInjection: true)
{
}
