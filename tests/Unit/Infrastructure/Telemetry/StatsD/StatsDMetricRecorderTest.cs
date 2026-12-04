using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Infrastructure.Telemetry.StatsD;
using AwesomeAssertions;
using Moq;
using StatsdClient;
using System.Globalization;

namespace Anarchy.Toolkit.Tests.Unit.Infrastructure.Telemetry.StatsD;

public class StatsDMetricRecorderTest
{
    [Fact]
    public void RecordMetrics_MapsValuesAndTagsWithoutChangingCulture()
    {
        var client = new Mock<IDogStatsd>();
        var recorder = new StatsDMetricRecorder(client.Object);
        var previousCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            KeyValuePair<string, object?>[] tags = [new("success", true), new("ratio", 1.5), new("missing", null)];
            recorder.IncrementCounter("requests", 3, tags);
            recorder.RecordGauge("depth", 2.5, tags);
            recorder.RecordHistogram("size", 4.5, tags);
            recorder.RecordDuration("duration", TimeSpan.FromMilliseconds(1250), tags);
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }

        client.Verify(c => c.Counter("requests", 3, 1, It.Is<string[]>(t => TagsMatch(t)), null, null), Times.Once);
        client.Verify(c => c.Gauge("depth", 2.5, 1, It.Is<string[]>(t => TagsMatch(t)), null, null), Times.Once);
        client.Verify(c => c.Histogram("size", 4.5, 1, It.Is<string[]>(t => TagsMatch(t)), null), Times.Once);
        client.Verify(c => c.Histogram("duration", 1.25, 1, It.Is<string[]>(t => TagsMatch(t)), null), Times.Once);
    }

    [Fact]
    public void RecordHistogram_WhenDistributionsEnabled_SendsDistributionInSeconds()
    {
        var client = new Mock<IDogStatsd>();
        var recorder = new StatsDMetricRecorder(client.Object, useDistributions: true);
        recorder.RecordHistogram("size", 42);
        recorder.RecordDuration("duration", TimeSpan.FromSeconds(1.5));

        client.Verify(c => c.Distribution("size", 42, 1, It.IsAny<string[]>(), null), Times.Once);
        client.Verify(c => c.Distribution("duration", 1.5, 1, It.IsAny<string[]>(), null), Times.Once);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RecordDuration_WhenMillisecondsSelected_UsesConfiguredSampleType(bool useDistributions)
    {
        var client = new Mock<IDogStatsd>();
        var options = new StatsDTelemetryOptions
        {
            UseDistributions = useDistributions,
            DurationUnit = StatsDDurationUnit.Milliseconds
        };
        var recorder = new StatsDMetricRecorder(client.Object, options);
        options.DurationUnit = StatsDDurationUnit.Seconds;
        options.UseDistributions = !useDistributions;

        recorder.RecordDuration("duration", TimeSpan.FromMilliseconds(1250), new KeyValuePair<string, object?>("success", true));
        recorder.RecordHistogram("size", 1.25);

        client.Verify(c => c.Histogram("duration", 1250, 1, It.Is<string[]>(t => t.SequenceEqual(new[] { "success:true" })), null),
            useDistributions ? Times.Never : Times.Once);
        client.Verify(c => c.Distribution("duration", 1250, 1, It.Is<string[]>(t => t.SequenceEqual(new[] { "success:true" })), null),
            useDistributions ? Times.Once : Times.Never);
        client.Verify(c => c.Histogram("size", 1.25, 1, It.IsAny<string[]>(), null),
            useDistributions ? Times.Never : Times.Once);
        client.Verify(c => c.Distribution("size", 1.25, 1, It.IsAny<string[]>(), null),
            useDistributions ? Times.Once : Times.Never);
    }

    [Fact]
    public void Options_DefaultToHistogramsAndSeconds()
    {
        var client = new Mock<IDogStatsd>();
        var recorder = new StatsDMetricRecorder(client.Object, new StatsDTelemetryOptions());

        recorder.RecordDuration("duration", TimeSpan.FromMilliseconds(1250));

        client.Verify(c => c.Histogram("duration", 1.25, 1, It.IsAny<string[]>(), null), Times.Once);
    }

    [Fact]
    public void Constructor_WhenDurationUnitIsInvalid_Throws()
    {
        var act = () => new StatsDMetricRecorder(Mock.Of<IDogStatsd>(), new StatsDTelemetryOptions
        {
            DurationUnit = (StatsDDurationUnit)42
        });
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public async Task FlushAsync_FlushesTheClientWithoutDisposingIt()
    {
        var client = new Mock<IDogStatsd>();
        IFlushableMetricRecorder recorder = new StatsDMetricRecorder(client.Object);

        await recorder.FlushAsync(TestContext.Current.CancellationToken);

        client.Verify(c => c.Flush(It.IsAny<bool>()), Times.Once);
        client.Verify(c => c.Dispose(), Times.Never);
    }

    [Fact]
    public async Task FlushAsync_WhenAlreadyCancelled_DoesNotFlush()
    {
        var client = new Mock<IDogStatsd>();
        IFlushableMetricRecorder recorder = new StatsDMetricRecorder(client.Object);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        Func<Task> act = () => recorder.FlushAsync(cancellation.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        client.Verify(c => c.Flush(It.IsAny<bool>()), Times.Never);
    }

    [Fact]
    public async Task FlushAsync_WhenClientFails_PropagatesTheFailure()
    {
        var client = new Mock<IDogStatsd>();
        client.Setup(c => c.Flush(It.IsAny<bool>())).Throws<InvalidOperationException>();
        IFlushableMetricRecorder recorder = new StatsDMetricRecorder(client.Object);

        Func<Task> act = () => recorder.FlushAsync(TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public void RecordGauge_WhenNameIsBlank_Throws()
    {
        var recorder = new StatsDMetricRecorder(Mock.Of<IDogStatsd>());
        var act = () => recorder.RecordGauge(" ", 1);
        act.Should().Throw<ArgumentException>();
    }

    private static bool TagsMatch(string[] tags) => tags.SequenceEqual(new[] { "success:true", "ratio:1.5" });
}
