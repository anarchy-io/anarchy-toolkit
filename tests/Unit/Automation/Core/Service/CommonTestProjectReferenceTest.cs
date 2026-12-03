using Anarchy.Toolkit.Automation.Core.Service;
using Anarchy.Toolkit.Automation.Core.Service.Exceptions;
using Anarchy.Toolkit.Automation.Helpers.Builds;
using AwesomeAssertions;
using System.Text;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Core.Service;

public sealed class CommonTestProjectReferenceTest
{
    [Fact]
    public void Find_UsesFalloutTestsRootAndConfiguredCommonProjectName()
    {
        var root = Directory.CreateTempSubdirectory("common-project-find-").FullName;
        try
        {
            var parametersPath = BuildEngineParameters.PathOf(root);
            Directory.CreateDirectory(Path.GetDirectoryName(parametersPath)!);
            File.WriteAllText(parametersPath, "{ \"TestsRoot\": \"tests/from-fallout\" }");
            AutomationPreferences.Read(root)
                .With("build.testsRoot", "\"tests/from-preference\"")
                .With("tests.commonProject", "\"SharedTests\"")
                .Save(root);
            var expected = Path.Combine(root, "tests", "from-fallout", "SharedTests", "SharedTests.csproj");
            Directory.CreateDirectory(Path.GetDirectoryName(expected)!);
            File.WriteAllText(expected, "<Project />");

            CommonTestProjectReference.Find(root).Should().Be(Path.GetFullPath(expected));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Ensure_AddsOnlyTheMissingUnconditionalReferenceAndIsIdempotent()
    {
        var root = Directory.CreateTempSubdirectory("common-project-reference-").FullName;
        try
        {
            var project = Path.Combine(root, "tests", "Shared", "Shared.csproj");
            Directory.CreateDirectory(Path.GetDirectoryName(project)!);
            const string original = "<Project>\n  <!-- Keep this user-owned content. -->\n</Project>\n";
            File.WriteAllText(project, original, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            var target = Path.Combine(root, "src", "Apps.Shop", "Apps.Shop.csproj");

            CommonTestProjectReference.Preflight(project, target);
            CommonTestProjectReference.Ensure(project, target).Should().BeTrue();
            var updated = File.ReadAllText(project);
            updated.Should().Contain("<!-- Keep this user-owned content. -->")
                .And.Contain("<ProjectReference Include=\"..\\..\\src\\Apps.Shop\\Apps.Shop.csproj\" />");
            File.ReadAllBytes(project).Take(3).Should().Equal(new byte[] { 0xEF, 0xBB, 0xBF });
            CommonTestProjectReference.Ensure(project, target).Should().BeFalse();
            File.ReadAllText(project).Should().Be(updated);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Find_WhenCommonProjectDoesNotExist_DoesNotCreateIt()
    {
        var root = Directory.CreateTempSubdirectory("common-project-missing-").FullName;
        try
        {
            AutomationPreferences.Read(root).With("tests.commonProject", "\"SharedTests\"").Save(root);

            CommonTestProjectReference.Find(root).Should().BeNull();
            Directory.Exists(Path.Combine(root, "tests")).Should().BeFalse();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Find_RejectsTraversalInConfiguredTestsRoot()
    {
        var root = Directory.CreateTempSubdirectory("common-project-unsafe-root-").FullName;
        try
        {
            AutomationPreferences.Read(root).With("build.testsRoot", "\"../outside\"").Save(root);

            var act = () => CommonTestProjectReference.Find(root);

            act.Should().Throw<InvalidTestRootException>();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
