using Amazon.Extensions.Configuration.SystemsManager;
using Anarchy.Toolkit.Bootstrap.Aws.Extensions.Microsoft.Extensions.Configuration;
using Anarchy.Toolkit.Core.Exceptions;
using AwesomeAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Moq;

namespace Anarchy.Toolkit.Tests.Unit.Bootstrap.Aws.Extensions.Microsoft.Extensions.Configuration;

public class AwsConfigurationBuilderExtensionsTest
{
    [Fact]
    public void AddAwsSystemsManagerParameterStore_WithExplicitPaths_AddsSourcesInOrderWithOptions()
    {
        var builder = new ConfigurationBuilder();
        var environment = Mock.Of<IHostEnvironment>(e => e.EnvironmentName == "Production");
        var reloadAfter = TimeSpan.FromMinutes(5);
        var previousLegacyPath = Environment.GetEnvironmentVariable("PARAMETER_STORE_CONFIGURATION_PATH");

        var result = builder.AddAwsSystemsManagerParameterStore(environment,
            new[] { "/application/shared", "/application/service" }, optional: true, reloadAfter: reloadAfter);

        result.Should().BeSameAs(builder);
        var sources = builder.Sources.Cast<SystemsManagerConfigurationSource>().ToArray();
        sources.Select(source => source.Path).Should().Equal("/application/shared", "/application/service");
        sources.Should().OnlyContain(source => source.Optional && source.ReloadAfter == reloadAfter);
        Environment.GetEnvironmentVariable("PARAMETER_STORE_CONFIGURATION_PATH").Should().Be(previousLegacyPath);
    }

    [Fact]
    public void AddAwsSystemsManagerParameterStore_WithEnvironmentPlaceholders_ExpandsEachOccurrence()
    {
        var first = $"ANARCHY_SSM_TEST_{Guid.NewGuid():N}";
        var second = $"ANARCHY_SSM_TEST_{Guid.NewGuid():N}";
        Environment.SetEnvironmentVariable(first, "test$stage");
        Environment.SetEnvironmentVariable(second, "service");
        try
        {
            var builder = new ConfigurationBuilder();
            var environment = Mock.Of<IHostEnvironment>(e => e.EnvironmentName == "Production");

            builder.AddAwsSystemsManagerParameterStore(environment,
                new[] { $"/application/${{env:{first}}}/${{env:{second}}}/${{env:{first}}}" });

            var source = builder.Sources.Should().ContainSingle().Which.Should()
                .BeOfType<SystemsManagerConfigurationSource>().Which;
            source.Path.Should().Be("/application/test$stage/service/test$stage");
            source.Optional.Should().BeFalse();
            source.ReloadAfter.Should().BeNull();
        }
        finally
        {
            Environment.SetEnvironmentVariable(first, null);
            Environment.SetEnvironmentVariable(second, null);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void AddAwsSystemsManagerParameterStore_WhenOptionalVariableIsMissing_SkipsOnlyItsPath(string? value)
    {
        var name = $"ANARCHY_SSM_TEST_{Guid.NewGuid():N}";
        Environment.SetEnvironmentVariable(name, value);
        try
        {
            var builder = new ConfigurationBuilder();
            var environment = Mock.Of<IHostEnvironment>(e => e.EnvironmentName == "Production");

            builder.AddAwsSystemsManagerParameterStore(environment,
                new[] { "/application/shared", $"/application/${{env:{name}}}", "/application/service" }, optional: true);

            builder.Sources.Cast<SystemsManagerConfigurationSource>().Select(source => source.Path)
                .Should().Equal("/application/shared", "/application/service");
        }
        finally
        {
            Environment.SetEnvironmentVariable(name, null);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void AddAwsSystemsManagerParameterStore_WhenRequiredVariableIsMissing_ThrowsWithoutAddingSources(string? value)
    {
        var name = $"ANARCHY_SSM_TEST_{Guid.NewGuid():N}";
        Environment.SetEnvironmentVariable(name, value);
        try
        {
            var builder = new ConfigurationBuilder();
            var environment = Mock.Of<IHostEnvironment>(e => e.EnvironmentName == "Production");

            Action act = () => builder.AddAwsSystemsManagerParameterStore(environment,
                new[] { "/application/shared", $"/application/${{env:{name}}}" });

            act.Should().Throw<MissingEnvironmentVariableException>().Which.VariableName.Should().Be(name);
            builder.Sources.Should().BeEmpty();
        }
        finally
        {
            Environment.SetEnvironmentVariable(name, null);
        }
    }

    [Fact]
    public void AddAwsSystemsManagerParameterStore_WhenLocal_DoesNotResolveOrAddSources()
    {
        var builder = new ConfigurationBuilder();
        var environment = Mock.Of<IHostEnvironment>(e => e.EnvironmentName == "Development");
        var name = $"ANARCHY_SSM_TEST_{Guid.NewGuid():N}";

        var result = builder.AddAwsSystemsManagerParameterStore(environment, new[] { $"/application/${{env:{name}}}" });

        result.Should().BeSameAs(builder);
        builder.Sources.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void AddAwsSystemsManagerParameterStore_WhenPathIsEmpty_ThrowsWithoutAddingSources(string path)
    {
        var builder = new ConfigurationBuilder();
        var environment = Mock.Of<IHostEnvironment>(e => e.EnvironmentName == "Production");

        Action act = () => builder.AddAwsSystemsManagerParameterStore(environment, new[] { "/application/shared", path });

        act.Should().Throw<EmptyArgumentException>();
        builder.Sources.Should().BeEmpty();
    }
}
