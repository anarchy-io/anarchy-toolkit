using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Service;
using Anarchy.Toolkit.Automation.Core.Service.Exceptions;
using Anarchy.Toolkit.Automation.Core.Template;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Core.Service;

public class ApplicationScaffolderTest
{
    private static readonly SharedAppSettings Shared = new("Shop.Infrastructure", "Shop.Bootstrap");

    [Theory]
    [InlineData(ApplicationKind.Api)]
    [InlineData(ApplicationKind.Ui)]
    public void Create_WebAppWithExtensibleSharedSettings_AddsAuthPartialWithoutChangingExistingFiles(ApplicationKind kind)
    {
        var root = Directory.CreateTempSubdirectory("shared-auth-scaffold-").FullName;
        try
        {
            var paths = CreateSharedFiles(root, extensible: true, moduleOverride: false);
            var originalAppSettings = File.ReadAllText(paths.AppSettings);
            var originalModuleAppSettings = File.ReadAllText(paths.ModuleAppSettings);
            var originalJson = File.ReadAllText(paths.Json);
            var app = Application(kind);

            ApplicationScaffolder.Create(root, SolutionLayout.Default, app, Versions(app), null, "Shop", Shared);

            File.ReadAllText(paths.AppSettings).Should().Be(originalAppSettings);
            File.ReadAllText(paths.ModuleAppSettings).Should().Be(originalModuleAppSettings);
            File.ReadAllText(paths.Json).Should().Be(originalJson);
            File.ReadAllText(paths.AuthSettings).Should().Contain("IAuthServiceAppSettings")
                .And.Contain("ClientId = \"api\"");

            var applicationDirectory = Path.Combine(root, SolutionLayout.Default.ProjectDirectory(app));
            File.Exists(Path.Combine(applicationDirectory, "appsettings.json")).Should().BeFalse();
            var startup = File.ReadAllText(Path.Combine(applicationDirectory, "Composition", $"{app.Name}Startup.cs"));
            startup.Should().Contain("Shop.Infrastructure.Entity.Configuration")
                .And.Contain("Shop.Bootstrap.DependencyInjection");
            if (kind == ApplicationKind.Api)
            {
                startup.Should().Contain(".SetupAuthorization(");
            }
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Create_WebAppWithNonPartialSharedSettings_ReportsConflictWithoutChangingFiles()
    {
        var root = Directory.CreateTempSubdirectory("shared-auth-conflict-").FullName;
        try
        {
            var paths = CreateSharedFiles(root, extensible: false, moduleOverride: false);
            var originalAppSettings = File.ReadAllText(paths.AppSettings);
            var originalModuleAppSettings = File.ReadAllText(paths.ModuleAppSettings);
            var originalJson = File.ReadAllText(paths.Json);
            var app = Application(ApplicationKind.Api);

            var error = Assert.Throws<SharedAppSettingsNotPartialException>(() =>
                ApplicationScaffolder.Create(root, SolutionLayout.Default, app, Versions(app), null, "Shop", Shared));

            error.Message.Should().Contain("AppSettings.cs is not partial").And.Contain("no shared settings files were changed");
            File.ReadAllText(paths.AppSettings).Should().Be(originalAppSettings);
            File.ReadAllText(paths.ModuleAppSettings).Should().Be(originalModuleAppSettings);
            File.ReadAllText(paths.Json).Should().Be(originalJson);
            File.Exists(paths.AuthSettings).Should().BeFalse();
            Directory.Exists(Path.Combine(root, SolutionLayout.Default.ProjectDirectory(app))).Should().BeFalse();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Create_WebAppWithExistingAuthPartial_ReportsConflictWithoutOverwritingIt()
    {
        var root = Directory.CreateTempSubdirectory("shared-auth-file-conflict-").FullName;
        try
        {
            var paths = CreateSharedFiles(root, extensible: true, moduleOverride: false);
            const string userFile = "// User-owned settings extension.\n";
            File.WriteAllText(paths.AuthSettings, userFile);
            var originalAppSettings = File.ReadAllText(paths.AppSettings);
            var originalModuleAppSettings = File.ReadAllText(paths.ModuleAppSettings);
            var originalJson = File.ReadAllText(paths.Json);
            var app = Application(ApplicationKind.Api);

            var error = Assert.Throws<SharedAuthSettingsFileConflictException>(() =>
                ApplicationScaffolder.Create(root, SolutionLayout.Default, app, Versions(app), null, "Shop", Shared));

            error.Message.Should().Contain("already exists").And.Contain("will not be overwritten");
            File.ReadAllText(paths.AppSettings).Should().Be(originalAppSettings);
            File.ReadAllText(paths.ModuleAppSettings).Should().Be(originalModuleAppSettings);
            File.ReadAllText(paths.Json).Should().Be(originalJson);
            File.ReadAllText(paths.AuthSettings).Should().Be(userFile);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Create_WebAppWithCustomSettingsModule_ReportsConflictWithoutChangingFiles()
    {
        var root = Directory.CreateTempSubdirectory("shared-auth-module-conflict-").FullName;
        try
        {
            var paths = CreateSharedFiles(root, extensible: true, moduleOverride: true);
            var originalAppSettings = File.ReadAllText(paths.AppSettings);
            var originalModuleAppSettings = File.ReadAllText(paths.ModuleAppSettings);
            var originalJson = File.ReadAllText(paths.Json);
            var app = Application(ApplicationKind.Api);

            var error = Assert.Throws<SharedAppSettingsModuleRegistrationNotConditionalException>(() =>
                ApplicationScaffolder.Create(root, SolutionLayout.Default, app, Versions(app), null, "Shop", Shared));

            error.Message.Should().Contain("ModuleAppSettings.cs does not conditionally register")
                .And.Contain("no shared settings files were changed");
            File.ReadAllText(paths.AppSettings).Should().Be(originalAppSettings);
            File.ReadAllText(paths.ModuleAppSettings).Should().Be(originalModuleAppSettings);
            File.ReadAllText(paths.Json).Should().Be(originalJson);
            File.Exists(paths.AuthSettings).Should().BeFalse();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static SharedPaths CreateSharedFiles(string root, bool extensible, bool moduleOverride)
    {
        var layout = SolutionLayout.Default;
        var infrastructure = Path.GetDirectoryName(Path.Combine(root, layout.LibraryProjectPath(SolutionLayout.InfrastructureLayer)))!;
        var bootstrap = Path.GetDirectoryName(Path.Combine(root, layout.LibraryProjectPath(SolutionLayout.BootstrapLayer)))!;
        var appSettings = Path.Combine(infrastructure, SharedAppSettingsTemplates.AppSettingsPath);
        var authSettings = Path.Combine(infrastructure, SharedAppSettingsTemplates.AuthServiceAppSettingsPath);
        var moduleAppSettings = Path.Combine(bootstrap, "DependencyInjection", "ModuleAppSettings.cs");
        var json = Path.Combine(bootstrap, "appsettings.json");
        Directory.CreateDirectory(Path.GetDirectoryName(appSettings)!);
        Directory.CreateDirectory(Path.GetDirectoryName(moduleAppSettings)!);

        var appSettingsContent = SharedAppSettingsTemplates.Infrastructure(Shared, withAuth: false)[SharedAppSettingsTemplates.AppSettingsPath];
        if (!extensible)
        {
            appSettingsContent = appSettingsContent.Replace("public sealed partial class AppSettings", "public sealed class AppSettings", StringComparison.Ordinal);
        }

        File.WriteAllText(appSettings, appSettingsContent);

        var moduleContent = moduleOverride
            ? """
                using Anarchy.Toolkit.Bootstrap.DependencyInjection.Module.Configuration.Entity;
                using Microsoft.Extensions.DependencyInjection;

                namespace Shop.Bootstrap.DependencyInjection;

                public sealed class ModuleAppSettings : ModuleAppSettingsBase<AppSettings>
                {
                    protected override IServiceCollection RegisterAdditionalTypesForSettings(IServiceCollection services) => services;
                }
                """
            : SharedAppSettingsTemplates.Bootstrap(Shared, withAuth: false)["DependencyInjection/ModuleAppSettings.cs"];
        File.WriteAllText(moduleAppSettings, moduleContent);

        const string appsettingsJson = """
            {
              // User comments and settings must survive scaffolding.
              "Custom": "preserve me"
            }
            """;
        File.WriteAllText(json, appsettingsJson);
        return new SharedPaths(appSettings, authSettings, moduleAppSettings, json);
    }

    [Theory]
    [InlineData(true, false, false, "container")]
    [InlineData(false, true, false, "API Gateway Lambda")]
    [InlineData(false, false, true, "event Lambda")]
    public void Validate_CliWithAHostOption_RejectsIt(bool container, bool apiLambda, bool eventLambda, string option)
    {
        var app = new ApplicationSpec(ApplicationKind.Cli, "Admin") { Container = container, ApiLambda = apiLambda, EventLambda = eventLambda };

        ApplicationScaffolder.Validate(SolutionLayout.Default, app, [])
            .Should().Be(new UnsupportedCliApplicationOptionException(option).Message);
        var create = () => ApplicationScaffolder.Create(Path.GetTempPath(), SolutionLayout.Default, app, Versions(app), null, "Shop");
        create.Should().Throw<UnsupportedCliApplicationOptionException>().Which.Option.Should().Be(option);
    }

    [Fact]
    public void Validate_ApiWithResponseStreaming_RequiresAnApiLambda()
    {
        var app = Application(ApplicationKind.Api) with { ResponseStreaming = true };

        ApplicationScaffolder.Validate(SolutionLayout.Default, app, []).Should().Contain("requires an API Gateway Lambda");
        ApplicationScaffolder.Validate(SolutionLayout.Default, app with { ApiLambda = true }, []).Should().BeNull();
    }

    [Fact]
    public void Create_Cli_WritesTheApplicationWithoutSharedAuthOrSettings()
    {
        var root = Directory.CreateTempSubdirectory("cli-scaffold-").FullName;
        try
        {
            var app = new ApplicationSpec(ApplicationKind.Cli, "Admin");

            ApplicationScaffolder.Validate(SolutionLayout.Default, app, []).Should().BeNull();
            ApplicationScaffolder.Create(root, SolutionLayout.Default, app, Versions(app), null, "Shop", Shared);

            var directory = Path.Combine(root, "src", "Apps", "Cli", "Admin");
            Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories)
                .Select(file => Path.GetRelativePath(directory, file).Replace('\\', '/'))
                .Should().BeEquivalentTo("Admin.csproj", "EntryPoint.cs", "Composition/AdminStartup.cs", "Presentation/Command/HelloCommand.cs");
            File.ReadAllText(Path.Combine(directory, "Admin.csproj"))
                .Should().Contain("<PackageReference Include=\"Anarchy.Toolkit.Runtime.Cli\" Version=\"1.2.3\" />");
            File.Exists(Path.Combine(root, "src", "Library", "Infrastructure", SharedAppSettingsTemplates.AuthServiceAppSettingsPath)).Should().BeFalse();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static ApplicationSpec Application(ApplicationKind kind) =>
        new(kind, kind == ApplicationKind.Api ? "Orders" : "Admin") { Swagger = false };

    private static ToolkitPackageVersions Versions(ApplicationSpec app) =>
        new(new Dictionary<string, string> { [app.PackageId] = "1.2.3" });

    private sealed record SharedPaths(string AppSettings, string AuthSettings, string ModuleAppSettings, string Json);
}
