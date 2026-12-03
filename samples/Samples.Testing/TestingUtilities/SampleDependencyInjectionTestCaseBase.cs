using Anarchy.Toolkit.Testing.Runtime.Web;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Anarchy.Toolkit.Samples.Testing.TestingUtilities;

/// <summary>Enables both built-in dependency-injection validations for sample web applications.</summary>
public abstract class SampleDependencyInjectionTestCaseBase<TEntryPoint>(WebApplicationFactory<TEntryPoint> factory)
    : DependencyInjectionTestCaseBase<TEntryPoint>(factory, validateDependencyInjection: true)
    where TEntryPoint : class
{
}
