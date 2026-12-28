using Anarchy.Toolkit.Automation.Build.Cli.Service;
using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Tests.Unit.Automation.Build.Cli.Fixture;
using AwesomeAssertions;
using System.Text;
using System.Xml.Linq;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Build.Cli.Service;

public sealed class LibraryProjectScaffolderTest : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("anarchy-library-").FullName;

    [Fact]
    public void Scaffold_FolderLayout_ExcludesNewAndExistingChildProjectsFromTheParent()
    {
        ToolkitSolutionFixture.CreateLibraryWorkspace(_root, SolutionLayout.Default);
        var parent = Path.Combine(_root, SolutionLayout.Default.LibraryProjectPath("Core"));
        var layer = Path.GetDirectoryName(parent)!;
        var original = File.ReadAllText(parent).Replace("</Project>", """
              <!-- Keep this formatting and explicit item. -->
              <ItemGroup><Compile Include='Other/Explicit.cs' /></ItemGroup>
            </Project>
            <!-- The actual closing tag precedes this comment: </Project> -->
            """, StringComparison.Ordinal).ReplaceLineEndings("\r\n");
        File.WriteAllText(parent, original, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        var expectedPrefix = original[..original.IndexOf("</Project>", StringComparison.Ordinal)];
        var initialBytes = File.ReadAllBytes(parent);
        var directSource = Path.Combine(layer, "Parent.cs");
        File.WriteAllText(directSource, "public class Parent;");

        var legacy = Path.Combine(layer, "Legacy");
        Directory.CreateDirectory(legacy);
        File.WriteAllText(Path.Combine(legacy, "Legacy.csproj"), """<Project Sdk="Microsoft.NET.Sdk" />""");

        var prompter = new ScriptedPrompter();
        var tool = new ToolApplication(prompter, ToolkitSolutionFixture.Versions, _root);
        var request = new[] { "scaffold", "library", "Orders", "--layer", "Core" };
        tool.Run([.. request, "--dry-run"], interactive: false).Should().Be(0, string.Join("\n", prompter.Errors));
        prompter.Progress.Should().Contain(line => line.Contains("Exclude nested libraries", StringComparison.Ordinal));
        File.ReadAllBytes(parent).Should().Equal(initialBytes);
        Directory.Exists(Path.Combine(layer, "Orders")).Should().BeFalse();

        tool.Run(request, interactive: false).Should().Be(0, string.Join("\n", prompter.Errors));
        tool.Run(["scaffold", "library", "Inventory.Events", "--layer", "Core"], interactive: false)
            .Should().Be(0, string.Join("\n", prompter.Errors));

        var parentText = File.ReadAllText(parent);
        parentText.Should().StartWith(expectedPrefix).And.EndWith(original[expectedPrefix.Length..]);
        File.ReadAllBytes(parent).AsSpan(0, 3).ToArray().Should().Equal(initialBytes[..3]);
        var patterns = XDocument.Parse(parentText).Root!.Elements("PropertyGroup")
            .Elements("DefaultItemExcludes").SelectMany(property => property.Value.Split(';')).ToArray();
        patterns.Where(pattern => pattern != "$(DefaultItemExcludes)").Should().BeEquivalentTo(
            "Legacy/**/*", "Orders/**/*", "Inventory.Events/**/*");
        File.ReadAllText(directSource).Should().Be("public class Parent;");
        File.Exists(Path.Combine(layer, "Orders", "Orders.csproj")).Should().BeTrue();
        File.Exists(Path.Combine(layer, "Inventory.Events", "Inventory.Events.csproj")).Should().BeTrue();

        tool.Run(request, interactive: false).Should().Be(1);
        File.ReadAllText(parent).Should().Be(parentText);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);
}
