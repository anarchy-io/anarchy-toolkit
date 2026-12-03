using Anarchy.Toolkit.Testing.Runtime.Web;
using AwesomeAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Anarchy.Toolkit.Tests.Unit.Testing.Runtime.Web;

public class DependencyInjectionTestCaseBaseTest
{
    [Fact]
    public void AllServices_ShouldBeValidAndResolvable_WhenValidationIsDisabledByDefault()
    {
        using var factory = new TestWebApplicationFactory<ScopedSingletonStartup>();

        var exception = Record.Exception(() => new TestDependencyInjectionCase<ScopedSingletonStartup>(factory)
            .AllServices_ShouldBeValidAndResolvable());

        exception.Should().BeNull();
    }

    [Fact]
    public void AllServices_ShouldPreserveFactoryValidationOptions_WhenValidationIsDisabledByDefault()
    {
        using var factory = new TestWebApplicationFactory<UnresolvableSingletonStartup>(builder =>
            builder.UseDefaultServiceProvider(options => options.ValidateOnBuild = true));

        var exception = Record.Exception(() => new TestDependencyInjectionCase<UnresolvableSingletonStartup>(factory)
            .AllServices_ShouldBeValidAndResolvable());

        exception.Should().NotBeNull();
        exception!.ToString().Should().Contain("Unable to resolve service");
    }

    [Fact]
    public void AllServices_ShouldRejectSingletonThatDependsOnScopedService_WhenValidationIsEnabled()
    {
        using var factory = new TestWebApplicationFactory<ScopedSingletonStartup>();

        var exception = Record.Exception(() => new TestDependencyInjectionCase<ScopedSingletonStartup>(factory, true)
            .AllServices_ShouldBeValidAndResolvable());

        exception.Should().NotBeNull();
        exception!.ToString().Should().Contain("Cannot consume scoped service");
    }

    [Fact]
    public void AllServices_ShouldAcceptValidServiceGraph_WhenValidationIsEnabled()
    {
        using var factory = new TestWebApplicationFactory<ValidStartup>();

        var exception = Record.Exception(() => new TestDependencyInjectionCase<ValidStartup>(factory, true)
            .AllServices_ShouldBeValidAndResolvable());

        exception.Should().BeNull();
    }

    private sealed class TestDependencyInjectionCase<TEntryPoint>(
        WebApplicationFactory<TEntryPoint> factory,
        bool validateDependencyInjection = false)
        : DependencyInjectionTestCaseBase<TEntryPoint>(factory, validateDependencyInjection)
        where TEntryPoint : class
    {
    }

    private sealed class TestWebApplicationFactory<TEntryPoint>(Action<IWebHostBuilder>? configure = null)
        : WebApplicationFactory<TEntryPoint>
        where TEntryPoint : class
    {
        protected override IHostBuilder CreateHostBuilder() =>
            Host.CreateDefaultBuilder().ConfigureWebHostDefaults(builder => builder
                .UseContentRoot(AppContext.BaseDirectory)
                .UseStartup<TEntryPoint>());

        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.UseContentRoot(AppContext.BaseDirectory);
            return base.CreateHost(builder);
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment(Environments.Production);
            builder.UseContentRoot(AppContext.BaseDirectory);
            configure?.Invoke(builder);
        }
    }

    public sealed class ScopedSingletonStartup
    {
        public void ConfigureServices(IServiceCollection services)
        {
            services.AddScoped<ScopedDependency>();
            services.AddSingleton<SingletonDependingOnScopedDependency>();
        }

        public void Configure(IApplicationBuilder application) => application.Run(context => context.Response.WriteAsync("ok"));
    }

    public sealed class UnresolvableSingletonStartup
    {
        public void ConfigureServices(IServiceCollection services) => services.AddSingleton<SingletonWithUnregisteredDependency>();

        public void Configure(IApplicationBuilder application) => application.Run(context => context.Response.WriteAsync("ok"));
    }

    public sealed class ValidStartup
    {
        public void ConfigureServices(IServiceCollection services)
        {
            services.AddScoped<ScopedDependency>();
            services.AddScoped<ScopedServiceDependingOnScopedDependency>();
        }

        public void Configure(IApplicationBuilder application) => application.Run(context => context.Response.WriteAsync("ok"));
    }

    public sealed class ScopedDependency
    {
    }

    public sealed class SingletonDependingOnScopedDependency
    {
        public SingletonDependingOnScopedDependency(ScopedDependency dependency) => Dependency = dependency;

        public ScopedDependency Dependency { get; }
    }

    public sealed class UnregisteredDependency
    {
    }

    public sealed class SingletonWithUnregisteredDependency
    {
        public SingletonWithUnregisteredDependency(UnregisteredDependency dependency) => Dependency = dependency;

        public UnregisteredDependency Dependency { get; }
    }

    public sealed class ScopedServiceDependingOnScopedDependency
    {
        public ScopedServiceDependingOnScopedDependency(ScopedDependency dependency) => Dependency = dependency;

        public ScopedDependency Dependency { get; }
    }
}
