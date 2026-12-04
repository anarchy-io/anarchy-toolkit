using Anarchy.Toolkit.Runtime.Host.Exceptions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Anarchy.Toolkit.Runtime.Host;

/// <summary>
/// Base entry point for Job hosts, building the host for the given startup type.
/// Disposing the entry point disposes the host and, with it, every disposable singleton it created.
/// </summary>
/// <remarks>
/// The host is built (but not started) in the constructor via <see cref="AppHostBuilder.ForJob{TJobStartup}(Action{IHostBuilder}, Action{HostBuilderContext, IConfigurationBuilder}, HostKind)"/>.
/// A job (or a serverless function class) typically derives from this type, keeps one instance per execution
/// environment and resolves its services from <see cref="App"/> in the handler. AWS Lambda functions derive from
/// <c>LambdaJobEntryPointBase</c> in <c>Anarchy.Toolkit.Runtime.Aws</c> instead.
/// </remarks>
/// <typeparam name="TJobStartup">The startup type used to configure services.</typeparam>
/// <example>
/// <code language="csharp">
/// public sealed class LocalJob : JobEntryPointBase&lt;Startup&gt;
/// {
///     public async Task RunAsync()
///     {
///         await using var scope = App.Services.CreateAsyncScope();
///         await scope.ServiceProvider.GetRequiredService&lt;IOrderHandler&gt;().HandleAsync();
///     }
/// }
/// </code>
/// </example>
public abstract class JobEntryPointBase<TJobStartup> : IDisposable, IAsyncDisposable
    where TJobStartup : class, IStartup
{
    /// <summary>The built job host.</summary>
    protected readonly IHost App;

    /// <summary>
    /// Builds the job host for <typeparamref name="TJobStartup"/>, calling <see cref="ConfigureHostBuilder"/> and
    /// <see cref="ConfigureAppConfiguration"/>, and registering <see cref="HostKind.Job"/> as <see cref="IAppHostContext"/>.
    /// </summary>
    protected JobEntryPointBase() : this(HostKind.Job)
    {
    }

    /// <summary>
    /// Builds the job host for <typeparamref name="TJobStartup"/>, registering <paramref name="kind"/> as
    /// <see cref="IAppHostContext"/> (e.g. <see cref="HostKind.LambdaJob"/>).
    /// </summary>
    /// <param name="kind">The kind of host.</param>
    protected JobEntryPointBase(HostKind kind)
    {
        // ReSharper disable VirtualMemberCallInConstructor: the hooks only configure the builder
        App = AppHostBuilder.ForJob<TJobStartup>(ConfigureHostBuilder, ConfigureAppConfiguration, kind);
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
    /// The application name, derived from the last segment of the assembly name.
    /// </summary>
    /// <exception cref="AppNameNotResolvedException">Thrown if the assembly name cannot be resolved.</exception>
    protected virtual string AppName {
        get =>
            GetType().Assembly.GetName().Name?.Split(".")[^1] ??
            throw new AppNameNotResolvedException(GetType());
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
