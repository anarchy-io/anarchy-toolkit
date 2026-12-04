using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Anarchy.Toolkit.Runtime.Host;

/// <summary>
/// Base entry point for Worker (EC2/systemd) hosts, building the host for the given startup type.
/// Disposing the entry point disposes the host and, with it, every disposable singleton it created.
/// </summary>
/// <remarks>
/// The host is built (but not started) in the constructor via <see cref="AppHostBuilder.ForWorker{TJobStartup}(Action{IHostBuilder}, Action{HostBuilderContext, IConfigurationBuilder}, AppHostOptions)"/>;
/// run it with <see cref="App"/> (e.g. <c>RunAsync()</c>).
/// </remarks>
/// <typeparam name="TJobStartup">The startup type used to configure services.</typeparam>
/// <example>
/// <code language="csharp">
/// public sealed class Program : WorkerEntryPointBase&lt;Startup&gt;
/// {
///     public static async Task Main()
///     {
///         await using var program = new Program();
///         await program.App.RunAsync();
///     }
/// }
/// </code>
/// </example>
public abstract class WorkerEntryPointBase<TJobStartup> : IDisposable, IAsyncDisposable
    where TJobStartup : class, IStartup
{
    /// <summary>The built worker host.</summary>
    public readonly IHost App;

    /// <summary>
    /// Builds the worker host for <typeparamref name="TJobStartup"/>, calling <see cref="ConfigureHostBuilder"/> and
    /// <see cref="ConfigureAppConfiguration"/>, and registering <see cref="HostKind.Worker"/> as <see cref="IAppHostContext"/>.
    /// </summary>
    protected WorkerEntryPointBase() : this(new AppHostOptions())
    {
    }

    /// <summary>
    /// Builds the worker host for <typeparamref name="TJobStartup"/> with the given options (e.g. without systemd).
    /// </summary>
    /// <param name="options">The host options.</param>
    protected WorkerEntryPointBase(AppHostOptions options)
    {
        // ReSharper disable VirtualMemberCallInConstructor: the hooks only configure the builder
        App = AppHostBuilder.ForWorker<TJobStartup>(ConfigureHostBuilder, ConfigureAppConfiguration, options);
        // ReSharper restore VirtualMemberCallInConstructor
    }

    /// <summary>
    /// Customises the host builder before the toolkit adds its own configuration, so it runs before the toolkit
    /// first evaluates the environment: the place for <c>AppEnvironments.Configure</c>/<c>Attach</c>, extra
    /// configuration sources or logging. Called from the constructor, so it must not rely on derived-class state.
    /// </summary>
    /// <param name="builder">The host builder.</param>
    protected virtual void ConfigureHostBuilder(IHostBuilder builder)
    {
    }

    /// <summary>
    /// Adds the application's own configuration sources (e.g. the AWS SSM Parameter Store) before the environment
    /// variables. Called while the host is built, from the constructor, so it must not rely on derived-class state.
    /// </summary>
    /// <param name="context">The host builder context (environment and configuration built so far).</param>
    /// <param name="builder">The configuration builder to add sources to.</param>
    protected virtual void ConfigureAppConfiguration(HostBuilderContext context, IConfigurationBuilder builder)
    {
    }

    /// <summary>
    /// Disposes the host and every disposable singleton it created.
    /// </summary>
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>Releases the resources held by this instance.</summary>
    /// <param name="disposing"><see langword="true"/> when called from <see cref="Dispose()"/>.</param>
    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            App.Dispose();
        }
    }

    /// <summary>
    /// Asynchronously disposes the host (synchronously when it is not <see cref="IAsyncDisposable"/>) and every
    /// disposable singleton it created.
    /// </summary>
    /// <returns>A task that completes when the host has been disposed.</returns>
    public async ValueTask DisposeAsync()
    {
        if (App is IAsyncDisposable asyncDisposable)
        {
            await asyncDisposable.DisposeAsync();
        }
        else
        {
            App.Dispose();
        }

        GC.SuppressFinalize(this);
    }
}
