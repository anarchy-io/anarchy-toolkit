using Anarchy.Toolkit.Bootstrap.Host;
using Anarchy.Toolkit.Runtime.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Runtime.Extensions.Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Anarchy.Toolkit.Runtime.Host;

/// <summary>
/// Builds configured <see cref="IHost"/> instances for Jobs and Workers (EC2/systemd).
/// </summary>
/// <remarks>
/// Environment variables are always added as a configuration source. Any other source (e.g. the AWS SSM Parameter
/// Store through <c>AddAwsSystemsManagerParameterStore</c> from <c>Anarchy.Toolkit.Bootstrap.Aws</c>) is the application's choice, made through
/// <c>configureAppConfiguration</c>; it runs before the environment variables so those keep the last word.
/// <para>The <c>configureHostBuilder</c> hook runs on the fresh builder, before the toolkit registers any of its own
/// callbacks, so whatever it registers (e.g. <c>AppEnvironments.Attach</c>, configuration sources, logging) runs
/// before the toolkit first evaluates the environment, including in <c>configureAppConfiguration</c>. Each host
/// registers an <see cref="IAppHostContext"/> (<see cref="HostKind.Job"/> or <see cref="HostKind.Worker"/> unless
/// told otherwise) with <c>TryAdd</c> before the startup's <c>ConfigureServices</c>.</para>
/// <para>Both builders start from <see cref="Microsoft.Extensions.Hosting.Host.CreateDefaultBuilder()"/>, use
/// <see cref="AppContext.BaseDirectory"/> as content root and bootstrap services through the
/// <see cref="IStartup"/> type argument, registering an <see cref="AppRunner"/> describing the
/// runner type. Usually used through <see cref="JobEntryPointBase{TJobStartup}"/> or
/// <see cref="WorkerEntryPointBase{TJobStartup}"/>.</para>
/// </remarks>
public class AppHostBuilder
{
    /// <summary>
    /// Builds a Job (a local run or a serverless function such as AWS Lambda) for the given startup type.
    /// </summary>
    /// <typeparam name="TJobStartup">The startup type used to configure services.</typeparam>
    /// <param name="configureAppConfiguration">Adds the application's own configuration sources.</param>
    /// <returns>The built, not yet started, host.</returns>
    /// <exception cref="Anarchy.Toolkit.Runtime.Host.Exceptions.MissingStartupConstructorException">
    /// Thrown if <typeparamref name="TJobStartup"/> has no <c>(IHostEnvironment, IConfiguration)</c> constructor.
    /// </exception>
    public static IHost ForJob<TJobStartup>(
        Action<HostBuilderContext, IConfigurationBuilder>? configureAppConfiguration = null)
        where TJobStartup : class, IStartup
    {
        return ForJob<TJobStartup>(null, configureAppConfiguration);
    }

    /// <summary>
    /// Builds a Job for the given startup type, letting <paramref name="configureHostBuilder"/> customise the host
    /// builder before the toolkit's own configuration.
    /// </summary>
    /// <typeparam name="TJobStartup">The startup type used to configure services.</typeparam>
    /// <param name="configureHostBuilder">Customises the host builder first (environment options, sources, logging).</param>
    /// <param name="configureAppConfiguration">Adds the application's own configuration sources.</param>
    /// <param name="kind">The kind of host registered as <see cref="IAppHostContext"/>.</param>
    /// <returns>The built, not yet started, host.</returns>
    /// <exception cref="Anarchy.Toolkit.Runtime.Host.Exceptions.MissingStartupConstructorException">
    /// Thrown if <typeparamref name="TJobStartup"/> has no <c>(IHostEnvironment, IConfiguration)</c> constructor.
    /// </exception>
    public static IHost ForJob<TJobStartup>(
        Action<IHostBuilder>? configureHostBuilder,
        Action<HostBuilderContext, IConfigurationBuilder>? configureAppConfiguration,
        HostKind kind = HostKind.Job)
        where TJobStartup : class, IStartup
    {
        return CreateJobBuilder<TJobStartup>(configureHostBuilder, configureAppConfiguration, kind).Build();
    }

    /// <summary>
    /// Creates the host builder that <see cref="ForJob{TJobStartup}(Action{IHostBuilder}, Action{HostBuilderContext, IConfigurationBuilder}, HostKind)"/>
    /// builds, so a program can add to it before building.
    /// </summary>
    /// <typeparam name="TJobStartup">The startup type used to configure services.</typeparam>
    /// <param name="configureHostBuilder">Customises the host builder first (environment options, sources, logging).</param>
    /// <param name="configureAppConfiguration">Adds the application's own configuration sources.</param>
    /// <param name="kind">The kind of host registered as <see cref="IAppHostContext"/>.</param>
    /// <returns>The host builder, not built yet.</returns>
    public static IHostBuilder CreateJobBuilder<TJobStartup>(
        Action<IHostBuilder>? configureHostBuilder = null,
        Action<HostBuilderContext, IConfigurationBuilder>? configureAppConfiguration = null,
        HostKind kind = HostKind.Job)
        where TJobStartup : class, IStartup
    {
        return CreateBaseBuilder<TJobStartup>(AppRunner.Types.Job, kind, configureHostBuilder, configureAppConfiguration);
    }

    /// <summary>
    /// Builds an EC2/systemd-hosted Worker for the given startup type.
    /// </summary>
    /// <remarks>
    /// Additionally enables systemd integration (<c>UseSystemd</c>) and reads <c>ASPNETCORE_</c>-prefixed environment
    /// variables into the host configuration.
    /// </remarks>
    /// <typeparam name="TJobStartup">The startup type used to configure services.</typeparam>
    /// <param name="configureAppConfiguration">Adds the application's own configuration sources.</param>
    /// <returns>The built, not yet started, host.</returns>
    /// <exception cref="Anarchy.Toolkit.Runtime.Host.Exceptions.MissingStartupConstructorException">
    /// Thrown if <typeparamref name="TJobStartup"/> has no <c>(IHostEnvironment, IConfiguration)</c> constructor.
    /// </exception>
    public static IHost ForWorker<TJobStartup>(
        Action<HostBuilderContext, IConfigurationBuilder>? configureAppConfiguration = null)
        where TJobStartup : class, IStartup
    {
        return ForWorker<TJobStartup>(null, configureAppConfiguration);
    }

    /// <summary>
    /// Builds a Worker for the given startup type, letting <paramref name="configureHostBuilder"/> customise the host
    /// builder before the toolkit's own configuration.
    /// </summary>
    /// <remarks>
    /// Reads <c>ASPNETCORE_</c>-prefixed environment variables into the host configuration and enables systemd
    /// integration unless <see cref="AppHostOptions.UseSystemd"/> is <see langword="false"/>.
    /// </remarks>
    /// <typeparam name="TJobStartup">The startup type used to configure services.</typeparam>
    /// <param name="configureHostBuilder">Customises the host builder first (environment options, sources, logging).</param>
    /// <param name="configureAppConfiguration">Adds the application's own configuration sources.</param>
    /// <param name="options">The host options; defaults keep the existing behaviour.</param>
    /// <returns>The built, not yet started, host.</returns>
    /// <exception cref="Anarchy.Toolkit.Runtime.Host.Exceptions.MissingStartupConstructorException">
    /// Thrown if <typeparamref name="TJobStartup"/> has no <c>(IHostEnvironment, IConfiguration)</c> constructor.
    /// </exception>
    public static IHost ForWorker<TJobStartup>(
        Action<IHostBuilder>? configureHostBuilder,
        Action<HostBuilderContext, IConfigurationBuilder>? configureAppConfiguration,
        AppHostOptions? options = null)
        where TJobStartup : class, IStartup
    {
        return CreateWorkerBuilder<TJobStartup>(configureHostBuilder, configureAppConfiguration, options).Build();
    }

    /// <summary>
    /// Creates the host builder that <see cref="ForWorker{TJobStartup}(Action{IHostBuilder}, Action{HostBuilderContext, IConfigurationBuilder}, AppHostOptions)"/>
    /// builds, so a program can add to it before building.
    /// </summary>
    /// <typeparam name="TJobStartup">The startup type used to configure services.</typeparam>
    /// <param name="configureHostBuilder">Customises the host builder first (environment options, sources, logging).</param>
    /// <param name="configureAppConfiguration">Adds the application's own configuration sources.</param>
    /// <param name="options">The host options; defaults keep the existing behaviour.</param>
    /// <returns>The host builder, not built yet.</returns>
    public static IHostBuilder CreateWorkerBuilder<TJobStartup>(
        Action<IHostBuilder>? configureHostBuilder = null,
        Action<HostBuilderContext, IConfigurationBuilder>? configureAppConfiguration = null,
        AppHostOptions? options = null)
        where TJobStartup : class, IStartup
    {
        options ??= new AppHostOptions();

        var builder = CreateBaseBuilder<TJobStartup>(
            AppRunner.Types.Ec2Worker, HostKind.Worker, configureHostBuilder, configureAppConfiguration);

        if (options.UseSystemd)
        {
            builder.UseSystemd();
        }

        return builder.ConfigureHostConfiguration(builderConfig => builderConfig.AddEnvironmentVariables("ASPNETCORE_"));
    }

    /// <summary>
    /// Creates the builder shared by jobs and workers: <see cref="Microsoft.Extensions.Hosting.Host.CreateDefaultBuilder()"/>
    /// with the content root at <see cref="AppContext.BaseDirectory"/>, <paramref name="configureHostBuilder"/>,
    /// <paramref name="configureAppConfiguration"/> followed by environment variables, <see cref="IAppHostContext"/>
    /// (<paramref name="kind"/>, with <c>TryAdd</c>) and <c>UseStartup&lt;TJobStartup&gt;(appRunnerType)</c>.
    /// </summary>
    /// <typeparam name="TJobStartup">The startup type used to configure services.</typeparam>
    /// <param name="appRunnerType">How the application is run.</param>
    /// <param name="kind">The kind of host registered as <see cref="IAppHostContext"/>.</param>
    /// <param name="configureHostBuilder">Customises the host builder first.</param>
    /// <param name="configureAppConfiguration">Adds the application's own configuration sources.</param>
    /// <returns>The host builder, not built yet.</returns>
    public static IHostBuilder CreateBaseBuilder<TJobStartup>(
        AppRunner.Types appRunnerType,
        HostKind kind,
        Action<IHostBuilder>? configureHostBuilder = null,
        Action<HostBuilderContext, IConfigurationBuilder>? configureAppConfiguration = null)
        where TJobStartup : class, IStartup
    {
        var builder = Microsoft.Extensions.Hosting.Host
            .CreateDefaultBuilder()
            .UseContentRoot(AppContext.BaseDirectory);

        configureHostBuilder?.Invoke(builder);

        return builder
                .ConfigureAppConfiguration((context, builderConfig) => {
                    configureAppConfiguration?.Invoke(context, builderConfig);
                    builderConfig.AddEnvironmentVariables();
                })
                .ConfigureServices(services => services.TryAddAppHostContext(kind))
                .UseStartup<TJobStartup>(appRunnerType)
            ;
    }
}
