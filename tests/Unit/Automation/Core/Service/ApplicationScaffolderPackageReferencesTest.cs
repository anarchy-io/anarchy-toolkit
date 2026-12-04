using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Service;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Core.Service;

public class ApplicationScaffolderPackageReferencesTest
{
    private static readonly ToolkitPackageVersions Versions = new(new Dictionary<string, string>
    {
        ["Anarchy.Toolkit.Runtime.Web"] = "2.0.0",
        ["Anarchy.Toolkit.Runtime.Web.Swagger"] = "2.3.0"
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Create_Api_WritesPackageReferencesAccordingToCentralManagement(bool central)
    {
        var root = Directory.CreateTempSubdirectory("api-package-references-").FullName;
        try
        {
            var props = Path.Combine(root, "Directory.Packages.props");
            if (central)
            {
                File.WriteAllText(props, "<Project><PropertyGroup><ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally></PropertyGroup></Project>");
            }

            var app = new ApplicationSpec(ApplicationKind.Api, "Orders");

            ApplicationScaffolder.Create(root, SolutionLayout.Default, app, Versions, null, "MyApp");

            var project = File.ReadAllText(Path.Combine(root, SolutionLayout.Default.ProjectPath(app)));
            if (central)
            {
                project.Should().Contain("<PackageReference Include=\"Anarchy.Toolkit.Runtime.Web\" />")
                    .And.Contain("<PackageReference Include=\"Anarchy.Toolkit.Runtime.Web.Swagger\" />")
                    .And.NotContain("Version=");
                File.ReadAllText(props).Should()
                    .Contain("<PackageVersion Include=\"Anarchy.Toolkit.Runtime.Web\" Version=\"2.0.0\" />")
                    .And.Contain("<PackageVersion Include=\"Anarchy.Toolkit.Runtime.Web.Swagger\" Version=\"2.3.0\" />");
            }
            else
            {
                project.Should().Contain("<PackageReference Include=\"Anarchy.Toolkit.Runtime.Web\" Version=\"2.0.0\" />")
                    .And.Contain("<PackageReference Include=\"Anarchy.Toolkit.Runtime.Web.Swagger\" Version=\"2.3.0\" />");
                File.Exists(props).Should().BeFalse();
            }
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Create_Api_WritesTheSelectedSwaggerTheme(bool theme)
    {
        var root = Directory.CreateTempSubdirectory("api-swagger-theme-").FullName;
        try
        {
            var app = new ApplicationSpec(ApplicationKind.Api, "Orders") { SwaggerTheme = theme };

            ApplicationScaffolder.Create(root, SolutionLayout.Default, app, Versions, null, "MyApp");

            var startup = File.ReadAllText(Path.Combine(root, SolutionLayout.Default.ProjectDirectory(app), "Composition", "OrdersStartup.cs"));
            startup.Should().Contain(".AddToolkitSwagger(ApiName, AppSettings, Environment)");
            if (theme)
            {
                startup.Should().NotContain("SwaggerThemeOptions");
            }
            else
            {
                startup.Should().Contain("using Anarchy.Toolkit.Runtime.Web.Swagger.Entity;")
                    .And.Contain("            .Configure<SwaggerThemeOptions>(theme => theme.Enabled = false);");
            }
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
