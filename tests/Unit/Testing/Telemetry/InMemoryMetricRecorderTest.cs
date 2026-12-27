using Anarchy.Toolkit.Testing.Telemetry;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Telemetry;

public class InMemoryMetricRecorderTest
{
    [Fact]
    public void Series_ReturnsTheRecordsCarryingAllTheTags()
    {
        var recorder = new InMemoryMetricRecorder();
        recorder.IncrementCounter("orders", 1, new("success", true), new("region", "eu"), new("tier", "gold"));
        recorder.IncrementCounter("orders", 2, new("success", true), new("region", "us"));
        recorder.IncrementCounter("orders", 3, new("success", false), new("region", "eu"));
        recorder.IncrementCounter("invoices", 4, new("success", true), new("region", "eu"));

        recorder.Series("orders", new("success", true), new("region", "eu"))
            .Should().ContainSingle().Which.Value.Should().Be(1);
        recorder.Series("orders", new KeyValuePair<string, object?>("success", true)).Should().HaveCount(2);
        recorder.Series("orders", new("success", false), new("region", "us")).Should().BeEmpty();
    }

    [Fact]
    public void Series_WithoutTags_ReturnsEveryRecordWithTheName()
    {
        var recorder = new InMemoryMetricRecorder();
        recorder.IncrementCounter("orders", 1, new KeyValuePair<string, object?>("success", true));
        recorder.IncrementCounter("orders");

        recorder.Series("orders").Should().Equal(recorder.Named("orders"));
    }
}
