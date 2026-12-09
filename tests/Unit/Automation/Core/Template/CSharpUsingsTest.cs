using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Entity.Preset;
using Anarchy.Toolkit.Automation.Core.Template;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Core.Template;

public class CSharpUsingsTest
{
    private static readonly SharedAppSettings Shared = new("Zeta.Infrastructure", "Zeta.Bootstrap");

    private static readonly ScaffoldExtras Extras = new()
    {
        Modules = new PresetCode { Usings = ["Zulu.Telemetry", "Acme.Telemetry"], Lines = ["new ModuleAcmeTelemetry()"] },
        HostBuilderHooks = new PresetCode { Usings = ["Zulu.Hosting", "Acme.Hosting"], Lines = ["AcmeEnvironments.Configure()"] },
        ParameterStorePaths = ["/zeta/orders"]
    };

    public static TheoryData<ApplicationKind> Kinds => [ApplicationKind.Api, ApplicationKind.Ui, ApplicationKind.Job, ApplicationKind.Cli];

    [Theory]
    [MemberData(nameof(Kinds))]
    public void ApplicationTemplates_WithRootNamespaceAfterAnarchy_SortUsingsAlphabetically(ApplicationKind kind)
    {
        var app = new ApplicationSpec(kind, "Orders") { Container = true, ApiLambda = kind == ApplicationKind.Api };
        var files = ApplicationTemplates.Render(new ApplicationContext(app, "Zeta.Orders", "Zeta.Orders", null, (5000, 5001), null)
        {
            Extras = Extras,
            ExtraPackages = app.PackageIds.Skip(1).Select(id => (id, (string?)null)).ToArray()
        });

        var sources = files.Where(file => file.Key.EndsWith(".cs", StringComparison.Ordinal)).ToArray();
        sources.Should().NotBeEmpty();
        foreach (var (path, content) in sources)
        {
            AssertSorted(path, content);
        }
    }

    [Fact]
    public void SharedTemplates_WithRootNamespaceAfterAnarchy_SortUsingsAndBraceBlocks()
    {
        var files = SharedAppSettingsTemplates.Bootstrap(Shared, withAuth: true)
            .Concat(SharedAppSettingsTemplates.Infrastructure(Shared, withAuth: true))
            .Append(new("AuthPartial.cs", SharedAppSettingsTemplates.AuthServiceAppSettings(Shared)))
            .Append(new("ModuleLibraryComposition.cs",
                SharedAppSettingsTemplates.LibraryComposition(Shared, new PresetCode { Usings = ["Zulu.Telemetry", "Acme.Telemetry"], Lines = ["new ModuleAcmeTelemetry()"] })))
            .Where(file => file.Key.EndsWith(".cs", StringComparison.Ordinal))
            .ToArray();

        foreach (var (path, content) in files)
        {
            AssertSorted(path, content);
        }

        files.Single(file => file.Key == "AuthPartial.cs").Value.Should().Contain("= new()\n    {\n");
        SharedAppSettingsTemplates.Bootstrap(Shared, withAuth: false)["DependencyInjection/ModuleAppSettings.cs"]
            .Should().Contain("IsAssignableFrom(typeof(AppSettings)))\n        {\n");
    }

    [Fact]
    public void Sort_OrdersPlainThenStaticThenAliasCaseInsensitively()
    {
        var sorted = CSharpUsings.Sort("using static System.Math;\nusing Zeta;\nusing X = System.Text;\nusing anarchy;\nusing Zeta;\n\nusing Beta;\n\nnamespace N;\n");

        sorted.Should().Be("using anarchy;\nusing Beta;\nusing Zeta;\nusing static System.Math;\nusing X = System.Text;\n\nnamespace N;\n");
    }

    private static void AssertSorted(string path, string content)
    {
        var usings = content.Split('\n').TakeWhile(line => line.StartsWith("using ", StringComparison.Ordinal)).ToArray();
        usings.Should().Equal(CSharpUsings.Sort(string.Join('\n', usings)).Split('\n'), $"the usings of {path} are sorted");
        usings.Where(line => !line.StartsWith("using static ", StringComparison.Ordinal) && !line.Contains('=', StringComparison.Ordinal))
            .Select(line => line.TrimEnd(';')).Should().BeInAscendingOrder(StringComparer.OrdinalIgnoreCase, $"the usings of {path} are alphabetical");
    }
}
