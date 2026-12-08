using Anarchy.Toolkit.Samples.Ui.Composition;
using Anarchy.Toolkit.Testing.Runtime.Web;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Anarchy.Toolkit.Samples.Testing.Ui;

/// <summary>Validates that the sample UI's registered services can be built and resolved.</summary>
public class SampleUiDependencyInjectionTest(WebApplicationFactory<SampleUiStartup> factory)
    : DependencyInjectionTestCaseBase<SampleUiStartup>(factory, validateDependencyInjection: true)
{
}
