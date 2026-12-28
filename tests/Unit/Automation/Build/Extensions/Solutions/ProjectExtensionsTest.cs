using Anarchy.Toolkit.Automation.Build.Extensions.Solutions;
using AwesomeAssertions;
using Fallout.Common.IO;
using Fallout.Persistence.Solution.Model;
using Fallout.Solutions;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Build.Extensions.Solutions;

public class ProjectExtensionsTest
{
    [Fact]
    public void ToProjectInfos_GivenEmptySolution_ReturnsNoProjects()
    {
        var solution = new Solution(new SolutionModel(), AbsolutePath.Create(Path.Combine(Path.GetTempPath(), "test.sln")));

        solution.ToProjectInfos(project => project.Name).Should().BeEmpty();
    }
}
