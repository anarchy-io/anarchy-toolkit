using Anarchy.Toolkit.Testing.Telemetry;
using Anarchy.Toolkit.Testing.Telemetry.Exceptions;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Telemetry;

public class ThrowingMetricRecorderTest
{
    [Fact]
    public void Record_WithoutChosenKinds_ThrowsOnEveryOperation()
    {
        var recorder = new ThrowingMetricRecorder();

        Action[] operations =
        [
            () => recorder.IncrementCounter("orders"),
            () => recorder.RecordGauge("orders", 1),
            () => recorder.RecordHistogram("orders", 1),
            () => recorder.RecordDuration("orders", TimeSpan.Zero)
        ];

        foreach (var operation in operations)
        {
            operation.Should().Throw<MetricRecordingException>().Which.MetricName.Should().Be("orders");
        }

        recorder.Attempts.Should().Be(4);
    }

    [Fact]
    public void Record_WithChosenKinds_ThrowsOnlyOnThem()
    {
        var recorder = new ThrowingMetricRecorder(MetricKind.Duration);

        var counter = () => recorder.IncrementCounter("orders");
        var duration = () => recorder.RecordDuration("orders", TimeSpan.Zero);

        counter.Should().NotThrow();
        duration.Should().Throw<MetricRecordingException>();
        recorder.Attempts.Should().Be(2);
    }
}
