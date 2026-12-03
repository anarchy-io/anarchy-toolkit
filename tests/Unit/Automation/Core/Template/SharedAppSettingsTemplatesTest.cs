using Anarchy.Toolkit.Automation.Core.Template;
using AwesomeAssertions;
using System.Text.Json.Nodes;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Core.Template;

public class SharedAppSettingsTemplatesTest
{
    private static readonly SharedAppSettings Shared = new("Shop.Infrastructure", "Shop.Bootstrap");

    [Fact]
    public void Bootstrap_WithoutAuth_DoesNotGenerateAuthService()
    {
        var files = SharedAppSettingsTemplates.Bootstrap(Shared, withAuth: false);

        JsonNode.Parse(files["appsettings.json"])!.AsObject().Should().NotContainKey("AuthService");
        files["DependencyInjection/ModuleAppSettings.cs"].Should().Contain("typeof(IAuthServiceAppSettings).IsAssignableFrom(typeof(AppSettings))")
            .And.Contain("TryAddSingleton<IAuthServiceAppSettings>");
        SharedAppSettingsTemplates.Infrastructure(Shared, withAuth: false)[SharedAppSettingsTemplates.AppSettingsPath]
            .Should().Contain("public sealed partial class AppSettings : IAppSettings")
            .And.NotContain("class AppSettings : IAuthServiceAppSettings");
    }

    [Fact]
    public void Bootstrap_WithAuth_GeneratesAuthService()
    {
        var files = SharedAppSettingsTemplates.Bootstrap(Shared, withAuth: true);

        JsonNode.Parse(files["appsettings.json"])!.AsObject().Should().ContainKey("AuthService");
        files["DependencyInjection/ModuleAppSettings.cs"].Should().Contain("IAuthServiceAppSettings");
        SharedAppSettingsTemplates.Infrastructure(Shared, withAuth: true)[SharedAppSettingsTemplates.AppSettingsPath]
            .Should().Contain("IAuthServiceAppSettings");
    }
}
