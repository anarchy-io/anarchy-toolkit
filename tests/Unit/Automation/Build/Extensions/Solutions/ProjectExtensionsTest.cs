using Anarchy.Toolkit.Automation.Build.Extensions.Solutions;
using Anarchy.Toolkit.Automation.Core.Entity;
using AwesomeAssertions;
using Fallout.Common.IO;
using Fallout.Persistence.Solution.Model;
using Fallout.Solutions;
using System.Runtime.CompilerServices;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Build.Extensions.Solutions;

public class ProjectExtensionsTest
{
    [Fact]
    public void ToProjectInfos_GivenEmptySolution_ReturnsNoProjectsForBothNamespaces()
    {
        var solution = new Solution(new SolutionModel(), AbsolutePath.Create(Path.Combine(Path.GetTempPath(), "test.sln")));

        solution.ToProjectInfos(project => project.Name).Should().BeEmpty();
#pragma warning disable CS0618 // Exercise the old source and binary entry point.
        Anarchy.Toolkit.Automation.Build.Extensions.Fallout.Solutions.ProjectExtensions.ToProjectInfos(solution, project => project.Name)
            .Should().BeEmpty();
#pragma warning restore CS0618
    }

    [Fact]
    public void LegacyType_PreservesTheExtensionSignaturesAndIsObsolete()
    {
        var legacy = typeof(Anarchy.Toolkit.Automation.Build.Extensions.Solutions.ProjectExtensions).Assembly.GetType("Anarchy.Toolkit.Automation.Build.Extensions.Fallout.Solutions.ProjectExtensions");

        legacy.Should().NotBeNull();
        legacy!.IsDefined(typeof(ObsoleteAttribute), false).Should().BeTrue();
        var contains = legacy.GetMethod("ContainsPackageReferenceToAny", [typeof(Project), typeof(IEnumerable<string>)]);
        contains.Should().NotBeNull();
        contains!.IsDefined(typeof(ExtensionAttribute), false).Should().BeTrue();
        contains.ReturnType.Should().Be(typeof(bool));
        var toInfos = legacy.GetMethod("ToProjectInfos", [typeof(Solution), typeof(Func<Project, string>)]);
        toInfos.Should().NotBeNull();
        toInfos!.IsDefined(typeof(ExtensionAttribute), false).Should().BeTrue();
        toInfos.ReturnType.Should().Be(typeof(IReadOnlyDictionary<SolutionProjectInfo, Project>));
    }
}
