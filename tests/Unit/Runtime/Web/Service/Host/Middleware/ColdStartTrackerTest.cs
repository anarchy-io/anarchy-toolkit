using Anarchy.Toolkit.Runtime.Extensions.System;
using Anarchy.Toolkit.Runtime.Web.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Runtime.Web.Service.Host.Middleware;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace Anarchy.Toolkit.Tests.Unit.Runtime.Web.Service.Host.Middleware;

public class ColdStartTrackerTest
{
    [Fact]
    public void IsFirstRequest_IsTrueOncePerControllerAndAction()
    {
        var tracker = new ColdStartTracker();

        tracker.IsFirstRequest("Orders", "Get").Should().BeTrue();
        tracker.IsFirstRequest("Orders", "Get").Should().BeFalse();
        tracker.IsFirstRequest("Orders", "Create").Should().BeTrue();
        tracker.IsFirstRequest("Users", "Get").Should().BeTrue();
    }

    [Fact]
    public void IsFirstRequest_WhenFull_ReportsUnknownActionsAsWarm()
    {
        var tracker = new ColdStartTracker(capacity: 2);

        tracker.IsFirstRequest("Orders", "First").Should().BeTrue();
        tracker.IsFirstRequest("Orders", "Second").Should().BeTrue();
        tracker.IsFirstRequest("Orders", "Third").Should().BeFalse();
        tracker.IsFirstRequest("Orders", "First").Should().BeFalse();
    }

    [Fact]
    public void IsFirstRequest_WithConcurrentFirstRequests_IsTrueForExactlyOne()
    {
        var tracker = new ColdStartTracker();
        var coldRequests = 0;

        Parallel.For(0, 1000, _ => {
            if (tracker.IsFirstRequest("Orders", "Get"))
            {
                Interlocked.Increment(ref coldRequests);
            }
        });

        coldRequests.Should().Be(1);
    }

    [Fact]
    public void Reset_MakesTheNextRequestColdAgainAndFreesTheCapacity()
    {
        var tracker = new ColdStartTracker(capacity: 1);
        tracker.IsFirstRequest("Orders", "Get");

        tracker.Reset();

        tracker.IsFirstRequest("Orders", "Create").Should().BeTrue();
    }

    [Fact]
    public async Task ProcessSnapshot_StartsOverOnlyAfterTheRestore()
    {
        await using var services = new ServiceCollection().AddToolkitRequestLogging().BuildServiceProvider();
        var tracker = services.GetRequiredService<ColdStartTracker>();
        tracker.IsFirstRequest("Orders", "Get").Should().BeTrue();

        await services.RunBeforeSnapshotAsync();
        tracker.IsFirstRequest("Orders", "Get").Should().BeFalse();

        await services.RunAfterRestoreAsync();
        tracker.IsFirstRequest("Orders", "Get").Should().BeTrue();
    }
}
