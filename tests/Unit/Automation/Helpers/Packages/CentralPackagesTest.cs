using Anarchy.Toolkit.Automation.Helpers.Packages;
using AwesomeAssertions;
using System.Xml.Linq;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Helpers.Packages;

public sealed class CentralPackagesTest : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("anarchy-central-").FullName;

    [Fact]
    public void Ensure_AddsAnUnconditionalPinWithoutChangingExistingConditionalPins()
    {
        var props = Path.Combine(_root, CentralPackages.FileName);
        const string original = """
            <Project>
              <Choose>
                <When Condition="'$(TargetFramework)' == 'net10.0'">
                  <ItemGroup><PackageVersion Include="Conditional" Version="1.0.0" /></ItemGroup>
                </When>
              </Choose>
              <ItemGroup Condition="'$(Configuration)' == 'Debug'">
                <PackageVersion Include="DebugOnly" Version="1.0.0" />
              </ItemGroup>
            </Project>
            """;
        File.WriteAllText(props, original);

        CentralPackages.Ensure(props, "Conditional", "2.0.0");
        File.ReadAllText(props).Should().Be(original);

        CentralPackages.Ensure(props, "Common", "3.0.0");

        var root = XDocument.Load(props).Root!;
        var pin = root.Elements("ItemGroup").Where(group => group.Attribute("Condition") is null)
            .Elements("PackageVersion").Should().ContainSingle().Which;
        pin.Attribute("Include")!.Value.Should().Be("Common");
        pin.Attribute("Version")!.Value.Should().Be("3.0.0");
        root.Element("Choose")!.Descendants("PackageVersion").Should().ContainSingle();
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);
}
