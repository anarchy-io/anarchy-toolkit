using Anarchy.Toolkit.Bootstrap.Extensions.Microsoft.Extensions.Hosting;
using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration;
using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration.Exceptions;
using Anarchy.Toolkit.Core.Exceptions;
using AwesomeAssertions;
using Microsoft.Extensions.Hosting;
using Moq;

namespace Anarchy.Toolkit.Tests.Unit.Bootstrap.Extensions.Microsoft.Extensions.Hosting;

public class HostEnvironmentEnvExtensionsTest
{
    [Theory]
    [InlineData(AppEnvironments.Development, true)]
    [InlineData("dEvElOpMeNt", true)]
    [InlineData(AppEnvironments.Local, true)]
    [InlineData("lOcAl", true)]
    [InlineData(AppEnvironments.Testing, false)]
    [InlineData(AppEnvironments.Acceptance, false)]
    [InlineData(AppEnvironments.Staging, false)]
    [InlineData("sTaGiNg", false)]
    [InlineData(AppEnvironments.Production, false)]
    [InlineData("Custom", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsLocalAndIsRemote_ClassifyEnvironment(string? name, bool isLocal)
    {
        var environment = Mock.Of<IHostEnvironment>(e => e.EnvironmentName == name);

        environment.IsLocal().Should().Be(isLocal);
        environment.IsRemote().Should().Be(!isLocal);
    }

    [Fact]
    public void AllAvailable_ContainsAllSupportedEnvironments()
    {
        AppEnvironments.AllAvailable.Should().BeEquivalentTo(
            AppEnvironments.Development,
            AppEnvironments.Local,
            AppEnvironments.Testing,
            AppEnvironments.Acceptance,
            AppEnvironments.Staging,
            AppEnvironments.Production);
        AppEnvironments.Staging.Should().Be(Environments.Staging);
    }

    [Fact]
    public void Configure_WhenDefaultPolicyIsAlreadyUsed_AllowsEquivalentOptionsAndRejectsConflicts()
    {
        var environment = Mock.Of<IHostEnvironment>(e => e.EnvironmentName == AppEnvironments.Local);
        environment.IsLocal().Should().BeTrue();

        var equivalent = new AppEnvironmentOptions();
        equivalent.LocalEnvironments.Clear();
        equivalent.LocalEnvironments.Add("local");
        equivalent.LocalEnvironments.Add("DEVELOPMENT");
        AppEnvironments.Configure(equivalent);

        var different = new AppEnvironmentOptions();
        different.LocalEnvironments.Add("Workstation");
        Action configure = () => AppEnvironments.Configure(different);
        configure.Should().Throw<AppEnvironmentsAlreadyEvaluatedException>();
        environment.IsLocal().Should().BeTrue();
    }

    [Fact]
    public void IsLocal_WhenLocal_IsNotFrameworkDevelopment()
    {
        var environment = Mock.Of<IHostEnvironment>(e => e.EnvironmentName == AppEnvironments.Local);

        environment.IsLocal().Should().BeTrue();
        environment.IsDevelopment().Should().BeFalse();
    }

    [Theory]
    [InlineData("tEsTiNg", true, false)]
    [InlineData("aCcEpTaNcE", false, true)]
    [InlineData("Custom", false, false)]
    public void IsTestingAndIsAcceptance_MatchNamedEnvironments(string name, bool isTesting, bool isAcceptance)
    {
        var environment = Mock.Of<IHostEnvironment>(e => e.EnvironmentName == name);

        environment.IsTesting().Should().Be(isTesting);
        environment.IsAcceptance().Should().Be(isAcceptance);
    }

    [Fact]
    public void Attach_IsolatesHostsAndOverridesTheDefaultPolicy()
    {
        var first = Environment("Workstation");
        var second = Environment("Workstation");
        var unattached = Environment("Workstation");

        AppEnvironments.Attach(first, Options("Workstation"));
        AppEnvironments.Attach(second, Options("Laptop"));

        first.IsLocal().Should().BeTrue();
        second.IsRemote().Should().BeTrue();
        unattached.IsRemote().Should().BeTrue();
        Environment(AppEnvironments.Development).IsLocal().Should().BeTrue();
    }

    [Fact]
    public void Attach_WhenDefaultsAreReplaced_KeepsDevelopmentLocal()
    {
        var environment = Environment("dEvElOpMeNt");
        var options = new AppEnvironmentOptions();
        options.LocalEnvironments.Clear();
        options.LocalEnvironments.Add("Workstation");

        AppEnvironments.Attach(environment, options);

        environment.IsLocal().Should().BeTrue();
    }

    [Fact]
    public void Attach_BeforeRead_ReplacesAndAfterRead_RejectsDifferentOptions()
    {
        var environment = Environment("Workstation");
        AppEnvironments.Attach(environment, Options("Laptop"));
        AppEnvironments.Attach(environment, Options("Workstation"));
        environment.IsLocal().Should().BeTrue();

        AppEnvironments.Attach(environment, Options("WORKSTATION"));
        Action attach = () => AppEnvironments.Attach(environment, Options("Laptop"));

        attach.Should().Throw<AppEnvironmentsAlreadyEvaluatedException>();
        environment.IsLocal().Should().BeTrue();
    }

    [Fact]
    public void Attach_WhenReadThroughDefaultPolicy_RejectsDifferentOptions()
    {
        var environment = Environment("Workstation");
        environment.IsRemote().Should().BeTrue();

        AppEnvironments.Attach(environment, new AppEnvironmentOptions());
        Action attach = () => AppEnvironments.Attach(environment, Options("Workstation"));

        attach.Should().Throw<AppEnvironmentsAlreadyEvaluatedException>();
        environment.IsRemote().Should().BeTrue();
    }

    [Fact]
    public void Attach_WhenNamesAreInvalid_LeavesEnvironmentUnattached()
    {
        var environment = Environment("Workstation");

        Action attach = () => AppEnvironments.Attach(environment, Options(" "));

        attach.Should().Throw<EmptyArgumentException>();
        AppEnvironments.Attach(environment, Options("Workstation"));
        environment.IsLocal().Should().BeTrue();
    }

    [Fact]
    public void Attach_WhenConcurrentAcrossHosts_KeepsEachHostsOptions()
    {
        var environments = Enumerable.Range(0, 100).Select(_ => Environment("Workstation")).ToArray();

        Parallel.For(0, environments.Length, i => {
            AppEnvironments.Attach(environments[i], i % 2 == 0 ? Options("Workstation") : new AppEnvironmentOptions());
            environments[i].IsLocal().Should().Be(i % 2 == 0);
        });
    }

    [Fact]
    public void Attach_WhenEquivalentCallsAreConcurrent_AllSucceed()
    {
        var environment = Environment("Workstation");

        Parallel.For(0, 100, _ => {
            AppEnvironments.Attach(environment, Options("workstation"));
            environment.IsLocal().Should().BeTrue();
        });
    }

    private static IHostEnvironment Environment(string name)
    {
        return Mock.Of<IHostEnvironment>(e => e.EnvironmentName == name);
    }

    private static AppEnvironmentOptions Options(string localName)
    {
        var options = new AppEnvironmentOptions();
        options.LocalEnvironments.Add(localName);
        return options;
    }
}
