using Anarchy.Toolkit.Core.Composition.Module;
using Anarchy.Toolkit.Core.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Runtime.Cli.Command;
using Anarchy.Toolkit.Runtime.Cli.Extensions.Microsoft.Extensions.DependencyInjection;
using Anarchy.Toolkit.Runtime.Cli.Service;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using System.Reflection;

namespace Anarchy.Toolkit.Runtime.Cli;

/// <summary>
/// The entry point of a command-line application: composes its services from a startup module, then runs the
/// <see cref="CliApplication"/> and returns its exit code.
/// </summary>
/// <remarks>
/// The configuration reads the optional <c>appsettings.json</c> and <c>appsettings.&lt;Environment&gt;.json</c> next to
/// the executable, then the environment variables; the environment name comes from <c>DOTNET_ENVIRONMENT</c>
/// (<c>Production</c> by default). The startup module registers the commands with <c>AddCliCommand&lt;T&gt;()</c> and
/// may call <c>AddCli(options)</c> or apply <c>ModuleCli</c> to name the application; otherwise it is named after the
/// entry assembly. Input is interactive unless it is redirected, and Ctrl+C cancels the running command.
/// </remarks>
/// <example>
/// <code language="csharp">
/// return await CliEntryPoint.RunAsync&lt;Startup&gt;(args);
///
/// public sealed class Startup : IDependencyInjectionModule
/// {
///     public IServiceCollection RegisterServices(IServiceCollection services, IConfiguration configuration,
///                                                IHostEnvironment environment) =>
///         services.AddCli(new CliApplicationOptions("my-tool")).AddCliCommand&lt;GreetCommand&gt;();
/// }
/// </code>
/// </example>
public static class CliEntryPoint
{
    /// <summary>Runs the command line with the services registered by <typeparamref name="TStartup"/>.</summary>
    /// <typeparam name="TStartup">The module that registers the commands and their dependencies.</typeparam>
    /// <param name="args">The command-line arguments, without the executable name.</param>
    /// <returns>The process exit code; see <see cref="CliExitCode"/>.</returns>
    public static Task<int> RunAsync<TStartup>(string[] args) where TStartup : class, IDependencyInjectionModule, new() =>
        RunAsync(args, new TStartup());

    /// <summary>Runs the command line with the services registered by <paramref name="startup"/>.</summary>
    /// <param name="args">The command-line arguments, without the executable name.</param>
    /// <param name="startup">The module that registers the commands and their dependencies.</param>
    /// <returns>The process exit code; see <see cref="CliExitCode"/>.</returns>
    public static async Task<int> RunAsync(string[] args, IDependencyInjectionModule startup)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(startup);

        var environment = CreateEnvironment();
        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile($"appsettings.{environment.EnvironmentName}.json", optional: true)
            .AddEnvironmentVariables()
            .Build();

        using var cancellation = new CancellationTokenSource();
        void Cancel(object? sender, ConsoleCancelEventArgs eventArgs)
        {
            eventArgs.Cancel = true;
            cancellation.Cancel();
        }

        Console.CancelKeyPress += Cancel;
        try
        {
            return await RunAsync(args, startup, configuration, environment, !Console.IsInputRedirected, cancellation.Token);
        }
        finally
        {
            Console.CancelKeyPress -= Cancel;
        }
    }

    /// <summary>Composes the services and runs the command line; the testable core of the public overloads.</summary>
    internal static async Task<int> RunAsync(IReadOnlyList<string> args, IDependencyInjectionModule startup,
                                             IConfiguration configuration, IHostEnvironment environment,
                                             bool interactive, CancellationToken cancellationToken)
    {
        var services = new ServiceCollection()
            .AddSingleton(configuration)
            .AddSingleton(environment)
            .UseModule(startup, configuration, environment);
        if (!services.Any(descriptor => descriptor.ServiceType == typeof(CliApplicationOptions)))
        {
            services.AddCli(new CliApplicationOptions(environment.ApplicationName));
        }

        await using var provider = services.BuildServiceProvider();
        return await provider.GetRequiredService<CliApplication>().RunAsync(args, interactive, cancellationToken);
    }

    private static HostingEnvironment CreateEnvironment()
    {
        var contentRoot = AppContext.BaseDirectory;
        return new HostingEnvironment
        {
            EnvironmentName = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") is { Length: > 0 } name ? name : Environments.Production,
            ApplicationName = Assembly.GetEntryAssembly()?.GetName().Name ?? "cli",
            ContentRootPath = contentRoot,
            ContentRootFileProvider = new PhysicalFileProvider(contentRoot)
        };
    }
}
