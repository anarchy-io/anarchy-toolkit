using Anarchy.Toolkit.Automation.Core.Entity;
using Anarchy.Toolkit.Automation.Core.Template;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Automation.Core.Template;

public sealed class JobWorkerTemplateTest
{
    [Fact]
    public void RenderWorkerJob_UsesToolkitWorkerWithProviderOptionsAndIterationCorrelationScope()
    {
        var app = new ApplicationSpec(ApplicationKind.Job, "Orders") { JobMode = JobExecutionMode.Worker };

        var files = Render(app);

        files["Core/Service/JobWorker.cs"].Should()
            .Contain("MonitoredWorkerBase")
            .And.Contain("IServiceProvider serviceProvider")
            .And.Contain("WorkerFailurePolicy.Rethrow")
            .And.Contain("BeginCorrelationScope()")
            .And.Contain("CreateAsyncScope()")
            .And.Contain("stoppingToken.ThrowIfCancellationRequested()")
            .And.Contain("RunAsync(\"worker\", stoppingToken)")
            .And.Contain("recurringIntervalInSeconds: 30, delayedIntervalInSeconds: 30");
        files["Core/Service/JobService.cs"].Should()
            .Contain("RunAsync(string input, CancellationToken? cancellationToken = null)")
            .And.Contain("token.ThrowIfCancellationRequested()")
            .And.Contain("}, token);");
        app.PackageIds.Should().Contain(ApplicationSpec.WorkersPackageId);
        files["Orders.csproj"].Should().Contain($"<PackageReference Include=\"{ApplicationSpec.WorkersPackageId}\" />");
    }

    [Fact]
    public void OneShotEntryPoints_KeepCallingJobServiceWithoutAnExplicitToken()
    {
        var files = Render(new ApplicationSpec(ApplicationKind.Job, "Orders")
        {
            JobMode = JobExecutionMode.Once,
            EventLambda = true
        });

        files["EntryPointLocal.cs"].Should().Contain("GetRequiredService<JobService>().RunAsync(input)");
        files["EntryPointLambda.cs"].Should().Contain("RunAsync(\"scheduled\")");
    }

    [Theory]
    [InlineData(JobExecutionMode.Worker, false, false, true)]
    [InlineData(JobExecutionMode.Worker, false, true, true)]
    [InlineData(JobExecutionMode.Once, false, false, false)]
    [InlineData(JobExecutionMode.Once, true, false, true)]
    public void RenderJob_IncludesWorkersPackageForEveryWorkerDependency(
        JobExecutionMode mode, bool heartbeat, bool container, bool expectsWorkers)
    {
        var app = new ApplicationSpec(ApplicationKind.Job, "Orders")
        {
            JobMode = mode,
            Heartbeat = heartbeat,
            Container = container
        };

        var files = Render(app);

        app.PackageIds.Contains(ApplicationSpec.WorkersPackageId).Should().Be(expectsWorkers);
        files["Orders.csproj"].Contains(ApplicationSpec.WorkersPackageId, StringComparison.Ordinal).Should().Be(expectsWorkers);
        files.ContainsKey("Core/Service/JobWorker.cs").Should().Be(mode == JobExecutionMode.Worker);
    }

    private static IReadOnlyDictionary<string, string> Render(ApplicationSpec app) =>
        ApplicationTemplates.Render(new ApplicationContext(app, "Orders", "Orders", null, null, null)
        {
            ExtraPackages = app.PackageIds.Skip(1).Select(id => (id, (string?)null)).ToArray()
        });
}
