using Anarchy.Toolkit.Core.Telemetry;
using AwesomeAssertions;
using Moq;

namespace Anarchy.Toolkit.Tests.Unit.Core.Telemetry;

public class IFlushableMetricRecorderTest
{
    [Fact]
    public async Task FlushAsync_WhenDecorated_ForwardsTheTokenToTheActiveRecorder()
    {
        var inner = new Mock<IMetricRecorder>();
        var flushable = inner.As<IFlushableMetricRecorder>();
        flushable.Setup(recorder => recorder.FlushAsync(It.IsAny<CancellationToken?>())).Returns(Task.CompletedTask);
        IFlushableMetricRecorder decorator = new ForwardingRecorder(inner.Object);
        var token = TestContext.Current.CancellationToken;

        await decorator.FlushAsync(token);

        flushable.Verify(recorder => recorder.FlushAsync(token), Times.Once);
    }

    [Fact]
    public void NullMetricRecorder_DoesNotRequireAFlushCapability()
    {
        ((IMetricRecorder)NullMetricRecorder.Instance).Should().NotBeAssignableTo<IFlushableMetricRecorder>();
    }

    private sealed class ForwardingRecorder(IMetricRecorder inner) : IMetricRecorder, IFlushableMetricRecorder
    {
        public void IncrementCounter(string name, long amount = 1, params KeyValuePair<string, object?>[] tags) =>
            inner.IncrementCounter(name, amount, tags);

        public void RecordGauge(string name, double value, params KeyValuePair<string, object?>[] tags) =>
            inner.RecordGauge(name, value, tags);

        public void RecordHistogram(string name, double value, params KeyValuePair<string, object?>[] tags) =>
            inner.RecordHistogram(name, value, tags);

        public void RecordDuration(string name, TimeSpan duration, params KeyValuePair<string, object?>[] tags) =>
            inner.RecordDuration(name, duration, tags);

        public Task FlushAsync(CancellationToken? cancellationToken = null) =>
            inner is IFlushableMetricRecorder flushable ? flushable.FlushAsync(cancellationToken) : Task.CompletedTask;
    }
}
