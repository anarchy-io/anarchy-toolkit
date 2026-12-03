using AwesomeAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Anarchy.Toolkit.Testing.Runtime.Web;

/// <summary>
/// Base class for checking that an ASP.NET Core application's dependency-injection services can be built.
/// </summary>
/// <typeparam name="TEntryPoint">The application's startup or entry-point type.</typeparam>
/// <param name="factory">The web-application factory used to host the application.</param>
/// <param name="validateDependencyInjection">
/// When <see langword="true"/>, enable both <c>ValidateScopes</c> and <c>ValidateOnBuild</c> for this test.
/// The default leaves the factory's service-provider settings unchanged.
/// </param>
/// <example>
/// <code language="csharp">
/// public class OrdersDependencyInjectionTest(WebApplicationFactory&lt;Startup&gt; factory)
///     : DependencyInjectionTestCaseBase&lt;Startup&gt;(factory, validateDependencyInjection: true);
/// </code>
/// </example>
public abstract class DependencyInjectionTestCaseBase<TEntryPoint>(
    WebApplicationFactory<TEntryPoint> factory,
    bool validateDependencyInjection = false)
    : IClassFixture<WebApplicationFactory<TEntryPoint>>
    where TEntryPoint : class
{
    /// <summary>
    /// Starts the application so its service provider is built with the configured validation options.
    /// </summary>
    [Fact]
    public void AllServices_ShouldBeValidAndResolvable()
    {
        using var validationFactory = validateDependencyInjection
            ? factory.WithWebHostBuilder(builder => builder.UseDefaultServiceProvider(options => {
                options.ValidateScopes = true;
                options.ValidateOnBuild = true;
            }))
            : null;
        using var client = (validationFactory ?? factory).CreateClient();

        client.Should().NotBeNull();
    }
}
