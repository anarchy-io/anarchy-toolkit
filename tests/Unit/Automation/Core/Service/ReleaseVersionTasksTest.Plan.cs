using Anarchy.Toolkit.Automation.Core.Service.Exceptions;
using AwesomeAssertions;
using static Anarchy.Toolkit.Automation.Core.Service.ReleaseVersionTasks;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Core.Service;

public partial class ReleaseVersionTasksTest
{
    [Fact]
    public void PlanRelease_UsesMaximumSeverityAcrossOverlappingRootsAndCycles()
    {
        var projects = new[] {
            Project("Automation", "2.3.4"), Project("WebTesting", "1.2.3"),
            Project("Shared", "4.2.1", "Automation", "WebTesting", "Cycle"),
            Project("Cycle", "1.0.0", "Shared"), Project("Unrelated", "1.0.0")
        };
        var baseline = projects.ToDictionary(p => p.Path, p => p.Version);
        var roots = ParseReleasePlan(" WebTesting=minor, Automation=major ");

        var edits = PlanRelease(projects, roots, baseline);

        edits.Keys.Should().Equal(projects[0].Path, projects[3].Path, projects[2].Path, projects[1].Path);
        edits[projects[0].Path].Should().Contain("<Version>3.0.0</Version>");
        edits[projects[1].Path].Should().Contain("<Version>1.3.0</Version>");
        edits[projects[2].Path].Should().Contain("<Version>5.0.0</Version>");
        edits[projects[3].Path].Should().Contain("<Version>2.0.0</Version>");
        edits.Should().NotContainKey(projects[4].Path);
        PlanRelease(projects.Reverse().ToArray(), ParseReleasePlan("Automation=major,WebTesting=minor"), baseline)
            .Should().Equal(edits);
    }

    [Fact]
    public void PlanRelease_ReusesSufficientPriorBumpsWithoutInflatingThem()
    {
        var projects = new[] { Project("A", "1.2.1"), Project("B", "1.3.4", "A") };
        var baseline = projects.ToDictionary(p => p.Path, _ => "1.2.0");

        var edits = PlanRelease(projects, ParseReleasePlan("A=patch"), baseline);

        edits.Should().BeEmpty();
    }

    [Theory]
    [InlineData("1.0.1", "minor")]
    [InlineData("0.9.9", "patch")]
    public void PlanRelease_RejectsInsufficientOrDecreasedExistingVersions(string current, string bump)
    {
        var project = Project("A", current);
        var baseline = new Dictionary<string, string> { [project.Path] = "1.0.0" };

        Action action = () => PlanRelease([project], ParseReleasePlan($"A={bump}"), baseline);

        action.Should().Throw<InsufficientReleasePlanVersionException>();
        project.Content.Should().Contain($"<Version>{current}</Version>");
    }

    [Fact]
    public void PlanRelease_RejectsExistingStrongerBumpThatWouldNotPropagate()
    {
        var projects = new[] { Project("A", "2.0.0"), Project("B", "1.0.0", "A") };
        var baseline = projects.ToDictionary(p => p.Path, _ => "1.0.0");

        Action action = () => PlanRelease(projects, ParseReleasePlan("A=patch"), baseline);

        action.Should().Throw<InconsistentReleasePlanException>();
        projects[1].Content.Should().Contain("<Version>1.0.0</Version>");
    }

    [Fact]
    public void PlanRelease_RequiresExplicitExemptionForNewProjectsAndPropagatesThroughThem()
    {
        var projects = new[] { Project("Root", "1.0.0"), Project("New", "1.0.0", "Root"), Project("Dependent", "3.2.1", "New") };
        var baseline = new Dictionary<string, string> { [projects[0].Path] = "1.0.0", [projects[2].Path] = "3.2.1" };
        var roots = ParseReleasePlan("Root=major");

        Action action = () => PlanRelease(projects, roots, baseline);
        action.Should().Throw<ReleasePlanBaselineMissingException>();
        var edits = PlanRelease(projects, roots, baseline, ParseReleaseExemptions("New"));
        edits.Should().NotContainKey(projects[1].Path);
        edits[projects[2].Path].Should().Contain("<Version>4.0.0</Version>");
    }

    [Fact]
    public void Validate_AcceptsNewOrUnchangedExemptionsAndRejectsBumpedOrUnknownOnes()
    {
        var projects = new[] { Project("A", "1.1.0"), Project("Initial", "1.0.0", "A"), Project("New", "1.0.0", "A"),
            Project("Bumped", "1.0.1") };
        var baseline = new Dictionary<string, string>
        {
            [projects[0].Path] = "1.0.0",
            [projects[1].Path] = "1.0.0",
            [projects[3].Path] = "1.0.0"
        };

        Validate(projects, baseline).Should().ContainSingle(e => e.Contains("Initial: needs at least a minor bump"));
        Validate(projects, baseline, null).Should().Equal(Validate(projects, baseline));
        Validate(projects, baseline, ParseReleaseExemptions("Initial,New")).Should().BeEmpty();
        ((Action)(() => Validate(projects, baseline, ParseReleaseExemptions("Bumped"))))
            .Should().Throw<InvalidReleasePlanExemptionException>();
        ((Action)(() => Validate(projects, baseline, ParseReleaseExemptions("Missing"))))
            .Should().Throw<InvalidReleasePlanExemptionException>();
    }

    [Fact]
    public void PlanRelease_ExemptsUnchangedBaselineButRejectsChangedOrUnrelatedExemptions()
    {
        var projects = new[] { Project("A", "1.0.0"), Project("Initial", "1.0.0", "A"), Project("Other", "1.0.0") };
        var baseline = projects.ToDictionary(p => p.Path, p => p.Version);
        var roots = ParseReleasePlan("A=minor");

        PlanRelease(projects, roots, baseline, ParseReleaseExemptions("Initial")).Should().ContainSingle();
        ((Action)(() => PlanRelease(projects, roots, baseline, ParseReleaseExemptions("Other"))))
            .Should().Throw<InvalidReleasePlanExemptionException>();
        baseline[projects[1].Path] = "0.9.0";
        ((Action)(() => PlanRelease(projects, roots, baseline, ParseReleaseExemptions("Initial"))))
            .Should().Throw<InvalidReleasePlanExemptionException>();
    }

    [Theory]
    [InlineData("")]
    [InlineData("A=minor,")]
    [InlineData("A=minor,a=major")]
    [InlineData("A=1")]
    [InlineData("A=patch=major")]
    [InlineData("=major")]
    public void ParseReleasePlan_RejectsMalformedAndDuplicateEntries(string plan) =>
        ((Action)(() => ParseReleasePlan(plan))).Should().Throw<InvalidReleasePlanEntryException>();

    [Theory]
    [InlineData("A,")]
    [InlineData("A,,B")]
    [InlineData("A,A")]
    [InlineData("A,a")]
    public void ParseReleaseExemptions_RejectsEmptyAndDuplicateEntries(string exemptions) =>
        ((Action)(() => ParseReleaseExemptions(exemptions))).Should().Throw<InvalidReleasePlanEntryException>();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void ParseReleaseExemptions_TreatsBlankAsNoExemptions(string? exemptions)
    {
        var projects = new[] { Project("A", "1.0.0"), Project("B", "1.0.0", "A") };
        var baseline = projects.ToDictionary(p => p.Path, p => p.Version);
        var parsed = ParseReleaseExemptions(exemptions);

        parsed.Should().BeEmpty();
        PlanRelease(projects, ParseReleasePlan("A=minor"), baseline, parsed).Should().HaveCount(2);
        Validate([projects[0] with { Version = "1.1.0" }, projects[1]], baseline, parsed)
            .Should().ContainSingle(e => e.Contains("B: needs at least a minor bump"));
    }

    [Theory]
    [InlineData("A", new[] { "A" })]
    [InlineData("A, B", new[] { "A", "B" })]
    public void ParseReleaseExemptions_ReadsTrimmedNames(string exemptions, string[] expected) =>
        ParseReleaseExemptions(exemptions).Should().BeEquivalentTo(expected);

    [Fact]
    public void PlanRelease_RejectsUnknownRootsAndUnsafeVersionContents()
    {
        var project = Project("A", "1.0.0") with { Content = "<Project><Version Condition='true'>1.0.0</Version></Project>" };
        var baseline = new Dictionary<string, string> { [project.Path] = "1.0.0" };

        ((Action)(() => PlanRelease([project], ParseReleasePlan("Missing=patch"), baseline))).Should().Throw<InvalidOperationException>();
        ((Action)(() => PlanRelease([project], ParseReleasePlan("A=patch"), baseline))).Should().Throw<UnsafeReleasePlanProjectException>();
    }
}
