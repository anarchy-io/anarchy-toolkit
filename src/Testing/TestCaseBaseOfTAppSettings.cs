using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration;
using Anarchy.Toolkit.Testing.Helpers.Tests;

namespace Anarchy.Toolkit.Testing;

/// <summary>
/// Test case exposing the test settings of the consumer's <typeparamref name="TAppSettings"/>, bound from the
/// <c>appsettings*.json</c> files embedded in the assembly declaring it.
/// </summary>
/// <typeparam name="TAppSettings">The consumer's concrete application settings type.</typeparam>
public abstract class TestCaseBase<TAppSettings> : TestCaseBase
    where TAppSettings : class, IAppSettings
{
    /// <summary>
    /// Gets the test settings bound to <typeparamref name="TAppSettings"/> (see <see cref="TestHelper.TestSettings{TAppSettings}"/>).
    /// </summary>
    /// <returns>The bound test settings.</returns>
    protected static TAppSettings TestSettings() => TestHelper.TestSettings<TAppSettings>();
}
