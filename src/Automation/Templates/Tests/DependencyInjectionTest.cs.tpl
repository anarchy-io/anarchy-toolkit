using Anarchy.Toolkit.Testing.Runtime.Web;
using Microsoft.AspNetCore.Mvc.Testing;

namespace {{TestNamespace}};

/// <summary>Validates the web application's service registrations.</summary>
public class EntryPointDependencyInjectionTest(WebApplicationFactory<global::{{StartupType}}> factory)
    : DependencyInjectionTestCaseBase<global::{{StartupType}}>(factory, validateDependencyInjection: true)
{
}
