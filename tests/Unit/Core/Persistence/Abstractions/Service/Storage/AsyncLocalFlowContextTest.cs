using Anarchy.Toolkit.Core.Persistence.Abstractions.Service.Storage;
using Anarchy.Toolkit.Testing;

namespace Anarchy.Toolkit.Tests.Unit.Core.Persistence.Abstractions.Service.Storage;

public class AsyncLocalFlowContextTest : TestCaseBase
{
    [Fact]
    public async Task RunAsync_WhenTokenIsAlreadyCanceled_RunsActionAndRestoresPreviousValue()
    {
        var sut = new AsyncLocalFlowContext<string>();
        using var cancellationSource = new CancellationTokenSource();
        cancellationSource.Cancel();
        var actionInvoked = false;

        var result = await sut.RunAsync("original", async () => {
            var nestedResult = await sut.RunAsync("nested", () => {
                actionInvoked = true;
                return Task.FromResult(sut.Value);
            }, cancellationSource.Token);

            Assert.Equal("nested", nestedResult);
            Assert.Equal("original", sut.Value);
            return "completed";
        }, TestContext.Current.CancellationToken);

        Assert.Equal("completed", result);
        Assert.True(actionInvoked);
        Assert.False(sut.HasValue);
    }

    [Fact]
    public async Task RunWithCancellationAsync_WhenAlreadyCanceled_SkipsActionAndRestoresPreviousValue()
    {
        var sut = new AsyncLocalFlowContext<string>();
        var token = new CancellationToken(canceled: true);

        await sut.RunAsync("original", async () => {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                sut.RunWithCancellationAsync("nested", () => Task.FromResult("unexpected"), token));
            Assert.Equal("original", sut.Value);
            return true;
        }, TestContext.Current.CancellationToken);

        Assert.False(sut.HasValue);
    }
}
