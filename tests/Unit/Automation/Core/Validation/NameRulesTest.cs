using Anarchy.Toolkit.Automation.Core.Validation;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Core.Validation;

public class NameRulesTest
{
    [Theory]
    [InlineData("Orders")]
    [InlineData("orders")]
    [InlineData("telemetry.Events")]
    [InlineData("Telemetry.MonitoringEvents")]
    [InlineData("Data.Postgres2.Migrations")]
    public void IsValidLibraryName_AcceptsDottedSegments(string name) =>
        NameRules.IsValidLibraryName(name).Should().BeTrue();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Telemetry.events")]
    [InlineData("Telemetry..Events")]
    [InlineData(".Telemetry")]
    [InlineData("Telemetry.")]
    [InlineData("Telemetry.2Events")]
    [InlineData("2Telemetry")]
    [InlineData("Tele_metry")]
    [InlineData("Tele-metry")]
    public void IsValidLibraryName_RejectsInvalidSegments(string? name) =>
        NameRules.IsValidLibraryName(name).Should().BeFalse();
}
