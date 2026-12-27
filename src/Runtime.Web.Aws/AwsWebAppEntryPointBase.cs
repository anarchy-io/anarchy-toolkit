using Amazon.Lambda.APIGatewayEvents;
using Amazon.Lambda.AspNetCoreServer;
using Amazon.Lambda.Core;
using Anarchy.Toolkit.Bootstrap.Aws.DependencyInjection.Module;
using Anarchy.Toolkit.Core.Telemetry.Extensions.System;
using Anarchy.Toolkit.Runtime.Extensions.System;
using Anarchy.Toolkit.Runtime.Host;
using Anarchy.Toolkit.Runtime.Host.Exceptions;
using Anarchy.Toolkit.Runtime.Web.Aws.Composition;
using Anarchy.Toolkit.Runtime.Web.Composition;

namespace Anarchy.Toolkit.Runtime.Web.Aws;

/// <summary>
///     This class extends from APIGatewayProxyFunction which contains the method FunctionHandlerAsync which is the
///     actual Lambda function entry point. The Lambda handler field should be set to
///     &lt;Assembly&gt;::&lt;Namespace&gt;.WebEntryPoint::FunctionHandlerAsync
/// </summary>
/// <remarks>
/// <see cref="Init(IWebHostBuilder)"/> adds the sources from <see cref="ConfigureAppConfiguration"/> followed by
/// environment variables and uses <typeparamref name="T"/> as startup. It also puts the AWS X-Ray trace id middleware
/// (<see cref="Extensions.Microsoft.AspNetCore.Builder.AmazonTraceIdApplicationBuilderExtensions"/>) in front of the
/// pipeline and registers <see cref="Anarchy.Toolkit.Bootstrap.Aws.Core.Service.IAmazonRequestContext"/>
/// (<see cref="ModuleAwsRequestContext"/>). The base class targets API Gateway REST APIs and HTTP API payload
/// version 1.0.
/// <para>With Lambda SnapStart, the registered <c>IProcessSnapshotParticipant</c>s run before the snapshot, after any
/// <c>GetBeforeSnapshotRequests</c>, and after each restore.</para>
/// </remarks>
/// <example>
/// <code language="csharp">
/// public class WebEntryPoint : AwsWebAppEntryPointBase&lt;Startup&gt;
/// {
///     protected override void ConfigureAppConfiguration(WebHostBuilderContext context, IConfigurationBuilder builder)
///     {
///         // e.g. add the AWS SSM Parameter Store for this application
///     }
/// }
/// </code>
/// </example>
/// <typeparam name="T">The startup class of the web application.</typeparam>
public abstract class AwsWebAppEntryPointBase<T> :
    // The base class must be set to match the AWS service invoking the Lambda function. If not Amazon.Lambda.AspNetCoreServer
    // will fail to convert the incoming request correctly into a valid ASP.NET Core request.
    //
    // API Gateway REST API                         -> Amazon.Lambda.AspNetCoreServer.APIGatewayProxyFunction
    // API Gateway HTTP API payload version 1.0     -> Amazon.Lambda.AspNetCoreServer.APIGatewayProxyFunction
    // API Gateway HTTP API payload version 2.0     -> Amazon.Lambda.AspNetCoreServer.APIGatewayHttpApiV2ProxyFunction
    // Application Load Balancer                    -> Amazon.Lambda.AspNetCoreServer.ApplicationLoadBalancerFunction
    //
    // Note: When using the AWS::Serverless::Function resource with an event type of "HttpApi" then payload version 2.0
    // will be the default, and you must make Amazon.Lambda.AspNetCoreServer.APIGatewayHttpApiV2ProxyFunction the base class.
    APIGatewayProxyFunction where T : class, IWebAppStartup
{
    /// <summary>
    ///     The builder has configuration, logging and Amazon API Gateway already configured. The startup class
    ///     needs to be configured in this method using the UseStartup&lt;&gt;() method.
    /// </summary>
    /// <param name="builder">The web host builder to configure.</param>
    /// <remarks>
    /// Calls <see cref="ConfigureWebHostBuilder"/> first, then adds the configuration sources, registers
    /// <see cref="HostKind.Lambda"/> as <see cref="IAppHostContext"/> (with <c>TryAdd</c>) and the startup.
    /// </remarks>
    protected override void Init(IWebHostBuilder builder)
    {
        AwsWebHostInitializer.Init<T>(builder, ConfigureWebHostBuilder, ConfigureAppConfiguration);
    }

    /// <summary>
    /// Serves one invocation, then flushes the buffered metrics (<c>FlushMetricsAsync</c>; a failed flush is logged,
    /// never thrown).
    /// </summary>
    /// <param name="request">The API Gateway request.</param>
    /// <param name="lambdaContext">The invocation's context.</param>
    /// <returns>The response.</returns>
    public override async Task<APIGatewayProxyResponse> FunctionHandlerAsync(APIGatewayProxyRequest request,
                                                                             ILambdaContext lambdaContext)
    {
        try
        {
            return await base.FunctionHandlerAsync(request, lambdaContext);
        }
        finally
        {
            if (_hostServicesForFlush is { } services)
            {
                await services.FlushMetricsAsync();
            }
        }
    }

    /// <summary>Keeps the host's services for the per-invocation metrics flush and registers the snapshot hooks.</summary>
    /// <param name="webHost">The created host.</param>
    protected override void PostCreateHost(IHost webHost)
    {
        base.PostCreateHost(webHost);
        _hostServicesForFlush = webHost.Services;

        // Before-snapshot hooks run last registered first: the base class registers its warm-up requests after this
        // method, so connections they open are cleared by the participants.
        RegisterSnapshotHooks(
            () => new ValueTask(webHost.Services.RunBeforeSnapshotAsync()),
            () => new ValueTask(webHost.Services.RunAfterRestoreAsync()));
    }

    /// <summary>
    /// Registers the callbacks that run the application's <c>IProcessSnapshotParticipant</c>s around a Lambda SnapStart
    /// snapshot, with <see cref="SnapshotRestore"/> by default. Called once, from the constructor, so an override (for
    /// example in tests) must not rely on derived-class state.
    /// </summary>
    /// <param name="beforeSnapshot">Runs before the snapshot.</param>
    /// <param name="afterRestore">Runs after each restore.</param>
    protected virtual void RegisterSnapshotHooks(Func<ValueTask> beforeSnapshot, Func<ValueTask> afterRestore)
    {
        SnapshotRestore.RegisterBeforeSnapshot(beforeSnapshot);
        SnapshotRestore.RegisterAfterRestore(afterRestore);
    }

    private IServiceProvider? _hostServicesForFlush;

    /// <summary>
    /// Customises the web host builder before the toolkit adds its own configuration, so it runs before the toolkit
    /// first evaluates the environment (including in <see cref="ConfigureAppConfiguration"/>): the place for
    /// <c>AppEnvironments.Configure</c>/<c>Attach</c>, extra configuration sources or logging. The Lambda runtime
    /// builds the host from the base constructor, so this must not rely on derived-class state.
    /// </summary>
    /// <param name="builder">The web host builder.</param>
    protected virtual void ConfigureWebHostBuilder(IWebHostBuilder builder)
    {
    }

    /// <summary>
    ///     Use this override to customize the services registered with the IHostBuilder.
    ///     It is recommended not to call ConfigureWebHostDefaults to configure the IWebHostBuilder inside this method.
    ///     Instead, customize the IWebHostBuilder in the Init(IWebHostBuilder) overload.
    /// </summary>
    /// <param name="builder">The generic host builder. The base implementation does nothing.</param>
    protected override void Init(IHostBuilder builder)
    {
        // Method intentionally left empty.
    }

    /// <summary>
    /// An overridable method that determines the project's name
    /// </summary>
    /// <remarks>Defaults to the last dot-separated segment of the entry point's assembly name.</remarks>
    /// <returns>The application name.</returns>
    /// <exception cref="Anarchy.Toolkit.Runtime.Host.Exceptions.AppNameNotResolvedException">The assembly name cannot be resolved.</exception>
    protected virtual string GetAppName()
    {
        return GetType().Assembly.GetName().Name?.Split(".")[^1] ??
               throw new AppNameNotResolvedException(GetType());
    }

    /// <summary>
    /// Adds the application's own configuration sources (e.g. the AWS SSM Parameter Store through
    /// <c>AddAwsSystemsManagerParameterStore</c>) before the environment variables.
    /// </summary>
    /// <remarks>
    /// This allows running the Lambda without physical configuration files while still supporting environment
    /// overrides and cloud-managed parameters. The base implementation adds nothing.
    /// </remarks>
    /// <param name="context">The web host builder context.</param>
    /// <param name="builder">The configuration builder to add sources to.</param>
    protected virtual void ConfigureAppConfiguration(WebHostBuilderContext context, IConfigurationBuilder builder)
    {
    }
}
