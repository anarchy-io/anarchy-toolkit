using Anarchy.Toolkit.Core.Extensions.System;
using Anarchy.Toolkit.Core.Health.Checks;
using Anarchy.Toolkit.Core.Health.Extensions.Microsoft.Extensions.DependencyInjection;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using HealthCheckContext = Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckContext;
using MicrosoftHealthCheck = Microsoft.Extensions.Diagnostics.HealthChecks.IHealthCheck;
using MicrosoftHealthCheckResult = Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckResult;

namespace Anarchy.Toolkit.Tests.Unit.Core.Health.Checks;

public class MicrosoftHealthCheckAdapterTest
{
    [Fact]
    public async Task AddMicrosoftHealthCheck_GenericOverloadRegistersSameNameOnlyOnce()
    {
        await using var provider = new ServiceCollection()
            .AddMicrosoftHealthCheck<ThrowingCheck>("dynamo")
            .AddMicrosoftHealthCheck<ThrowingCheck>("dynamo")
            .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        await using var scope = provider.CreateAsyncScope();

        var checks = scope.ServiceProvider.GetServices<IHealthCheck>().ToArray();
        var outcome = await checks.Single().RunAsync(TestContext.Current.CancellationToken);

        outcome.Name.Should().Be("dynamo");
    }

    [Fact]
    public async Task AddMicrosoftHealthCheck_FactoryOverloadRegistersSameNameOnlyOnce()
    {
        var factoryCalls = 0;
        await using var provider = new ServiceCollection()
            .AddMicrosoftHealthCheck("custom", _ => {
                factoryCalls++;
                return new FixedCheck(MicrosoftHealthCheckResult.Healthy());
            })
            .AddMicrosoftHealthCheck("custom", _ => {
                factoryCalls++;
                return new FixedCheck(MicrosoftHealthCheckResult.Unhealthy("should not be used"));
            })
            .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        await using var scope = provider.CreateAsyncScope();

        var checks = scope.ServiceProvider.GetServices<IHealthCheck>().ToArray();

        checks.Should().ContainSingle();
        factoryCalls.Should().Be(1);
        (await checks[0].RunAsync(TestContext.Current.CancellationToken)).Result.Should().Be(HealthCheckResult.Passed.ToDescription());
    }

    [Fact]
    public async Task RunAsync_PassesHealthyAndDegradedChecks()
    {
        var healthy = await new MicrosoftHealthCheckAdapter("redis",
            new FixedCheck(MicrosoftHealthCheckResult.Healthy())).RunAsync(TestContext.Current.CancellationToken);
        var degraded = await new MicrosoftHealthCheckAdapter("redis",
            new FixedCheck(MicrosoftHealthCheckResult.Degraded("slow"))).RunAsync(TestContext.Current.CancellationToken);

        healthy.Name.Should().Be("redis");
        healthy.Result.Should().Be(HealthCheckResult.Passed.ToDescription());
        healthy.Problem.Should().BeNull();
        degraded.Result.Should().Be(HealthCheckResult.Passed.ToDescription());
    }

    [Fact]
    public async Task RunAsync_FailsUnhealthyChecksWithTheirExceptionOrDescription()
    {
        var withException = await new MicrosoftHealthCheckAdapter("redis",
                new FixedCheck(MicrosoftHealthCheckResult.Unhealthy("down", new TimeoutException("timed out"))))
            .RunAsync(TestContext.Current.CancellationToken);
        var withDescription = await new MicrosoftHealthCheckAdapter("redis",
                new FixedCheck(MicrosoftHealthCheckResult.Unhealthy("down")))
            .RunAsync(TestContext.Current.CancellationToken);

        withException.Result.Should().Be(HealthCheckResult.Failed.ToDescription());
        withException.Problem!.FinalException.Should().Be("timed out");
        withDescription.Problem!.FinalException.Should().Be("down");
    }

    [Fact]
    public async Task RunAsync_FailsWhenTheCheckThrowsAndPassesItsRegistrationName()
    {
        var check = new ThrowingCheck();

        var outcome = await new MicrosoftHealthCheckAdapter("dynamo", check).RunAsync(TestContext.Current.CancellationToken);

        outcome.Result.Should().Be(HealthCheckResult.Failed.ToDescription());
        outcome.Problem!.FinalException.Should().Be("boom");
        check.RegistrationName.Should().Be("dynamo");
    }

    [Fact]
    public async Task AddMicrosoftHealthCheck_RegistersAScopedToolkitCheck()
    {
        await using var provider = new ServiceCollection()
            .AddMicrosoftHealthCheck<ThrowingCheck>("dynamo")
            .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        await using var scope = provider.CreateAsyncScope();

        var check = scope.ServiceProvider.GetServices<IHealthCheck>().Single();

        check.Should().BeOfType<MicrosoftHealthCheckAdapter>();
        (await check.RunAsync(TestContext.Current.CancellationToken)).Name.Should().Be("dynamo");
    }

    private sealed class FixedCheck(MicrosoftHealthCheckResult result) : MicrosoftHealthCheck
    {
        public Task<MicrosoftHealthCheckResult> CheckHealthAsync(HealthCheckContext context,
                                                                 CancellationToken cancellationToken = default) =>
            Task.FromResult(result);
    }

    private sealed class ThrowingCheck : MicrosoftHealthCheck
    {
        public string? RegistrationName { get; private set; }

        public Task<MicrosoftHealthCheckResult> CheckHealthAsync(HealthCheckContext context,
                                                                 CancellationToken cancellationToken = default)
        {
            RegistrationName = context.Registration.Name;
            throw new InvalidOperationException("boom");
        }
    }
}
