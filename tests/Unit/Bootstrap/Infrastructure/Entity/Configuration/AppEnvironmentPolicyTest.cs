using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration;
using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration.Exceptions;
using Anarchy.Toolkit.Core.Exceptions;
using AwesomeAssertions;

namespace Anarchy.Toolkit.Tests.Unit.Bootstrap.Infrastructure.Entity.Configuration;

// These tests use private policy instances. The policy behind AppEnvironments is process-wide and has no reset, so no
// test may call AppEnvironments.Configure with a set that differs from the defaults.
public class AppEnvironmentPolicyTest
{
    [Fact]
    public void Configure_SnapshotsLocalNamesAndAcceptsEquivalentSets()
    {
        var policy = new AppEnvironmentPolicy();
        var options = new AppEnvironmentOptions();
        options.LocalEnvironments.Add("Workstation");

        policy.Configure(options);
        options.LocalEnvironments.Clear();
        options.LocalEnvironments.Add("Later");

        policy.IsLocal("WORKSTATION").Should().BeTrue();
        policy.IsLocal("development").Should().BeTrue();
        policy.IsLocal("Later").Should().BeFalse();

        var equivalent = new AppEnvironmentOptions();
        equivalent.LocalEnvironments.Clear();
        equivalent.LocalEnvironments.Add("workstation");
        equivalent.LocalEnvironments.Add("LOCAL");
        equivalent.LocalEnvironments.Add("DEVELOPMENT");
        policy.Configure(equivalent);
    }

    [Fact]
    public void Configure_WhenAlreadyConfigured_RejectsDifferentSetsEvenBeforeRead()
    {
        var policy = new AppEnvironmentPolicy();
        policy.Configure(new AppEnvironmentOptions());
        var different = new AppEnvironmentOptions();
        different.LocalEnvironments.Add("Workstation");

        Action configure = () => policy.Configure(different);

        configure.Should().Throw<AppEnvironmentsAlreadyEvaluatedException>();
        policy.IsLocal("Workstation").Should().BeFalse();
    }

    [Fact]
    public void IsLocal_WhenReadBeforeConfigure_FreezesDefaults()
    {
        var policy = new AppEnvironmentPolicy();
        policy.IsLocal("Unknown").Should().BeFalse();
        var different = new AppEnvironmentOptions();
        different.LocalEnvironments.Add("Workstation");

        Action configure = () => policy.Configure(different);

        configure.Should().Throw<AppEnvironmentsAlreadyEvaluatedException>();
        policy.Configure(new AppEnvironmentOptions());
        policy.IsLocal("Local").Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(null)]
    public void Configure_WhenNamesAreInvalid_DoesNotFreezePolicy(string? name)
    {
        var policy = new AppEnvironmentPolicy();
        var invalid = new AppEnvironmentOptions();
        invalid.LocalEnvironments.Add(name!);

        Action configure = () => policy.Configure(invalid);

        configure.Should().Throw<EmptyArgumentException>();
        var valid = new AppEnvironmentOptions();
        valid.LocalEnvironments.Add("Workstation");
        policy.Configure(valid);
        policy.IsLocal("Workstation").Should().BeTrue();
    }

    [Fact]
    public void Configure_WhenDefaultsAreReplaced_KeepsDevelopmentLocal()
    {
        var policy = new AppEnvironmentPolicy();
        var options = new AppEnvironmentOptions();
        options.LocalEnvironments.Clear();
        options.LocalEnvironments.Add("Workstation");
        policy.Configure(options);

        policy.IsLocal("workstation").Should().BeTrue();
        policy.IsLocal("Development").Should().BeTrue();
        policy.IsLocal("Local").Should().BeFalse();
        policy.IsLocal(null).Should().BeFalse();
    }

    [Fact]
    public void ConfigureAndRead_WhenConcurrent_ChooseOneWholePolicy()
    {
        var policy = new AppEnvironmentPolicy();
        var options = new AppEnvironmentOptions();
        options.LocalEnvironments.Add("Workstation");
        Exception? error = null;
        var firstRead = false;

        Parallel.Invoke(
            () => firstRead = policy.IsLocal("Workstation"),
            () => error = Record.Exception(() => policy.Configure(options)));

        if (error is null)
        {
            firstRead.Should().BeTrue();
            policy.IsLocal("Workstation").Should().BeTrue();
        }
        else
        {
            error.Should().BeOfType<AppEnvironmentsAlreadyEvaluatedException>();
            firstRead.Should().BeFalse();
            policy.IsLocal("Workstation").Should().BeFalse();
        }
    }

    [Fact]
    public void Configure_WhenEquivalentCallsAreConcurrent_AllSucceed()
    {
        var policy = new AppEnvironmentPolicy();

        Parallel.For(0, 100, _ => policy.Configure(new AppEnvironmentOptions()));

        policy.IsLocal("LOCAL").Should().BeTrue();
        policy.IsLocal("Unknown").Should().BeFalse();
    }

    [Fact]
    public void Configure_WhenDifferentCallsAreConcurrent_OnlyOnePolicyWins()
    {
        var policy = new AppEnvironmentPolicy();
        var first = new AppEnvironmentOptions();
        first.LocalEnvironments.Add("First");
        var second = new AppEnvironmentOptions();
        second.LocalEnvironments.Add("Second");
        Exception? firstError = null;
        Exception? secondError = null;

        Parallel.Invoke(
            () => firstError = Record.Exception(() => policy.Configure(first)),
            () => secondError = Record.Exception(() => policy.Configure(second)));

        if (firstError is null)
        {
            secondError.Should().BeOfType<AppEnvironmentsAlreadyEvaluatedException>();
            policy.IsLocal("First").Should().BeTrue();
            policy.IsLocal("Second").Should().BeFalse();
        }
        else
        {
            firstError.Should().BeOfType<AppEnvironmentsAlreadyEvaluatedException>();
            secondError.Should().BeNull();
            policy.IsLocal("First").Should().BeFalse();
            policy.IsLocal("Second").Should().BeTrue();
        }
    }

    [Fact]
    public void Attach_BeforeRead_ReplacesDifferentSets()
    {
        var policy = new AppEnvironmentPolicy(AppEnvironmentPolicy.CreateSnapshot(Options("First")));

        policy.Attach(AppEnvironmentPolicy.CreateSnapshot(Options("Second")));

        policy.IsLocal("First").Should().BeFalse();
        policy.IsLocal("second").Should().BeTrue();
    }

    [Fact]
    public void Attach_AfterRead_AcceptsEquivalentSetsAndRejectsDifferentOnes()
    {
        var policy = new AppEnvironmentPolicy(AppEnvironmentPolicy.CreateSnapshot(Options("First")));
        policy.IsLocal("First").Should().BeTrue();

        policy.Attach(AppEnvironmentPolicy.CreateSnapshot(Options("FIRST")));
        Action attach = () => policy.Attach(AppEnvironmentPolicy.CreateSnapshot(Options("Second")));

        attach.Should().Throw<AppEnvironmentsAlreadyEvaluatedException>();
        policy.IsLocal("First").Should().BeTrue();
        policy.IsLocal("Second").Should().BeFalse();
    }

    [Fact]
    public void AttachAndRead_WhenConcurrent_ChooseOneWholePolicy()
    {
        var policy = new AppEnvironmentPolicy(AppEnvironmentPolicy.CreateSnapshot(Options("First")));
        Exception? error = null;
        var firstRead = false;

        Parallel.Invoke(
            () => firstRead = policy.IsLocal("Second"),
            () => error = Record.Exception(() => policy.Attach(AppEnvironmentPolicy.CreateSnapshot(Options("Second")))));

        if (error is null)
        {
            policy.IsLocal("Second").Should().BeTrue();
        }
        else
        {
            error.Should().BeOfType<AppEnvironmentsAlreadyEvaluatedException>();
            firstRead.Should().BeFalse();
            policy.IsLocal("Second").Should().BeFalse();
        }
    }

    private static AppEnvironmentOptions Options(string localName)
    {
        var options = new AppEnvironmentOptions();
        options.LocalEnvironments.Add(localName);
        return options;
    }
}
