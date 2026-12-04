using Amazon.Lambda.APIGatewayEvents;
using Amazon.Lambda.ApplicationLoadBalancerEvents;
using Amazon.Lambda.AspNetCoreServer;
using Amazon.Lambda.Core;
using Amazon.Lambda.Core.ResponseStreaming;
using Anarchy.Toolkit.Core.Telemetry.Extensions.System;
using Anarchy.Toolkit.Runtime.Web.Aws.Composition;
using Anarchy.Toolkit.Runtime.Web.Composition;

namespace Anarchy.Toolkit.Runtime.Web.Aws;

/// <summary>
/// Lambda entry point that serves the same <typeparamref name="T"/> startup behind API Gateway REST APIs (and HTTP
/// APIs with payload 1.0), HTTP APIs with payload 2.0 and Application Load Balancers.
/// </summary>
/// <remarks>
/// <para>Point the function's handler at the method of its trigger:
/// <c>&lt;Assembly&gt;::&lt;Namespace&gt;.EntryPointLambda::RestApiHandlerAsync</c>, <c>::HttpApiV2HandlerAsync</c> or
/// <c>::AlbHandlerAsync</c>. Each trigger has its own <c>Amazon.Lambda.AspNetCoreServer</c> function, created on its
/// first invocation, so a function deployed for one trigger builds exactly one host.</para>
/// <para>Every handler runs the same host steps as <see cref="AwsWebAppEntryPointBase{T}"/>
/// (<see cref="ConfigureWebHostBuilder"/> first, <see cref="ConfigureAppConfiguration"/>, environment variables,
/// <c>HostKind.Lambda</c>, the X-Ray trace id middleware and <c>IAmazonRequestContext</c>) and flushes buffered metrics
/// after each invocation. With <see cref="ResponseStreaming"/> the response is streamed to the client instead of being
/// buffered; it applies to the whole function, so deploy a streaming route as its own function from the same
/// assembly.</para>
/// </remarks>
/// <example>
/// <code language="csharp">
/// public sealed class EntryPointLambda : AwsWebAppMultiTriggerEntryPointBase&lt;Startup&gt;;
///
/// // handler: MyApi::MyApi.EntryPointLambda::HttpApiV2HandlerAsync
/// </code>
/// </example>
/// <typeparam name="T">The startup class of the web application.</typeparam>
public abstract class AwsWebAppMultiTriggerEntryPointBase<T> where T : class, IWebAppStartup
{
    private readonly Lazy<RestApiFunction> _restApi;
    private readonly Lazy<HttpApiV2Function> _httpApiV2;
    private readonly Lazy<AlbFunction> _alb;

    /// <summary>Creates the entry point; no host is built until a handler is invoked.</summary>
    protected AwsWebAppMultiTriggerEntryPointBase()
    {
        _restApi = new Lazy<RestApiFunction>(() => Configure(new RestApiFunction(this)));
        _httpApiV2 = new Lazy<HttpApiV2Function>(() => Configure(new HttpApiV2Function(this)));
        _alb = new Lazy<AlbFunction>(() => Configure(new AlbFunction(this)));
    }

    /// <summary>
    /// Whether responses are streamed (<c>EnableResponseStreaming</c>) instead of buffered. Defaults to
    /// <see langword="false"/>. Streaming needs a function URL or API Gateway integration configured for response
    /// streaming; the handler then returns <see langword="null"/> and writes the response to the stream.
    /// </summary>
    protected virtual bool ResponseStreaming => false;

    /// <summary>The number of hosts built so far by this entry point (one per invoked trigger).</summary>
    public int HostsBuilt => (_restApi.IsValueCreated ? 1 : 0) + (_httpApiV2.IsValueCreated ? 1 : 0) + (_alb.IsValueCreated ? 1 : 0);

    /// <summary>The handler for API Gateway REST APIs and HTTP APIs with payload format 1.0.</summary>
    /// <param name="request">The request.</param>
    /// <param name="context">The invocation's context.</param>
    /// <returns>The response; <see langword="null"/> when streaming.</returns>
    public Task<APIGatewayProxyResponse> RestApiHandlerAsync(APIGatewayProxyRequest request, ILambdaContext context) =>
        InvokeAsync(_restApi.Value, function => function.FunctionHandlerAsync(request, context));

    /// <summary>The handler for API Gateway HTTP APIs with payload format 2.0 (recommended for new APIs).</summary>
    /// <param name="request">The request.</param>
    /// <param name="context">The invocation's context.</param>
    /// <returns>The response; <see langword="null"/> when streaming.</returns>
    public Task<APIGatewayHttpApiV2ProxyResponse> HttpApiV2HandlerAsync(APIGatewayHttpApiV2ProxyRequest request, ILambdaContext context) =>
        InvokeAsync(_httpApiV2.Value, function => function.FunctionHandlerAsync(request, context));

    /// <summary>The handler for Application Load Balancer targets.</summary>
    /// <param name="request">The request.</param>
    /// <param name="context">The invocation's context.</param>
    /// <returns>The response; <see langword="null"/> when streaming.</returns>
    public Task<ApplicationLoadBalancerResponse> AlbHandlerAsync(ApplicationLoadBalancerRequest request, ILambdaContext context) =>
        InvokeAsync(_alb.Value, function => function.FunctionHandlerAsync(request, context));

    /// <summary>
    /// Customises the web host builder before the toolkit adds its own configuration (see
    /// <see cref="AwsWebAppEntryPointBase{T}"/>): the place for <c>AppEnvironments.Configure</c>/<c>Attach</c>, extra
    /// configuration sources or logging.
    /// </summary>
    /// <param name="builder">The web host builder.</param>
    protected virtual void ConfigureWebHostBuilder(IWebHostBuilder builder)
    {
    }

    /// <summary>Customises the generic host builder. The base implementation does nothing.</summary>
    /// <param name="builder">The generic host builder.</param>
    protected virtual void ConfigureHostBuilder(IHostBuilder builder)
    {
    }

    /// <summary>Adds the application's own configuration sources before the environment variables.</summary>
    /// <param name="context">The web host builder context.</param>
    /// <param name="builder">The configuration builder.</param>
    protected virtual void ConfigureAppConfiguration(WebHostBuilderContext context, IConfigurationBuilder builder)
    {
    }

    /// <summary>
    /// Creates the stream a streamed response is written to (<see cref="ResponseStreaming"/>). Returns
    /// <see langword="null"/> (the default) for the Lambda runtime's response stream; override it in tests.
    /// </summary>
    /// <param name="prelude">The status code and headers of the response.</param>
    /// <returns>The stream, or <see langword="null"/> for the runtime's.</returns>
    protected virtual Stream? CreateResponseStream(HttpResponseStreamPrelude prelude) => null;

    /// <summary>Called once per built host, after it is created.</summary>
    /// <param name="host">The host.</param>
    protected virtual void OnHostCreated(IHost host)
    {
    }

    private TFunction Configure<TFunction>(TFunction function) where TFunction : IToolkitFunction
    {
        function.SetResponseStreaming(ResponseStreaming);
        return function;
    }

    private static async Task<TResponse> InvokeAsync<TFunction, TResponse>(TFunction function, Func<TFunction, Task<TResponse>> handler)
        where TFunction : IToolkitFunction
    {
        try
        {
            return await handler(function);
        }
        finally
        {
            if (function.Services is { } services)
            {
                await services.FlushMetricsAsync();
            }
        }
    }

    private void InitWebHost(IWebHostBuilder builder) =>
        AwsWebHostInitializer.Init<T>(builder, ConfigureWebHostBuilder, ConfigureAppConfiguration);

    private interface IToolkitFunction
    {
        IServiceProvider? Services { get; }

        void SetResponseStreaming(bool enabled);
    }

    private sealed class RestApiFunction(AwsWebAppMultiTriggerEntryPointBase<T> owner)
        : APIGatewayProxyFunction(StartupMode.FirstRequest), IToolkitFunction
    {
        public IServiceProvider? Services { get; private set; }

        public void SetResponseStreaming(bool enabled) => EnableResponseStreaming = enabled;

        protected override void Init(IWebHostBuilder builder) => owner.InitWebHost(builder);

        protected override void Init(IHostBuilder builder) => owner.ConfigureHostBuilder(builder);

        protected override Stream CreateLambdaResponseStream(HttpResponseStreamPrelude prelude) =>
            owner.CreateResponseStream(prelude) ?? base.CreateLambdaResponseStream(prelude);

        protected override void PostCreateHost(IHost webHost)
        {
            base.PostCreateHost(webHost);
            Services = webHost.Services;
            owner.OnHostCreated(webHost);
        }
    }

    private sealed class HttpApiV2Function(AwsWebAppMultiTriggerEntryPointBase<T> owner)
        : APIGatewayHttpApiV2ProxyFunction(StartupMode.FirstRequest), IToolkitFunction
    {
        public IServiceProvider? Services { get; private set; }

        public void SetResponseStreaming(bool enabled) => EnableResponseStreaming = enabled;

        protected override void Init(IWebHostBuilder builder) => owner.InitWebHost(builder);

        protected override void Init(IHostBuilder builder) => owner.ConfigureHostBuilder(builder);

        protected override Stream CreateLambdaResponseStream(HttpResponseStreamPrelude prelude) =>
            owner.CreateResponseStream(prelude) ?? base.CreateLambdaResponseStream(prelude);

        protected override void PostCreateHost(IHost webHost)
        {
            base.PostCreateHost(webHost);
            Services = webHost.Services;
            owner.OnHostCreated(webHost);
        }
    }

    private sealed class AlbFunction(AwsWebAppMultiTriggerEntryPointBase<T> owner)
        : ApplicationLoadBalancerFunction(StartupMode.FirstRequest), IToolkitFunction
    {
        public IServiceProvider? Services { get; private set; }

        public void SetResponseStreaming(bool enabled) => EnableResponseStreaming = enabled;

        protected override void Init(IWebHostBuilder builder) => owner.InitWebHost(builder);

        protected override void Init(IHostBuilder builder) => owner.ConfigureHostBuilder(builder);

        protected override Stream CreateLambdaResponseStream(HttpResponseStreamPrelude prelude) =>
            owner.CreateResponseStream(prelude) ?? base.CreateLambdaResponseStream(prelude);

        protected override void PostCreateHost(IHost webHost)
        {
            base.PostCreateHost(webHost);
            Services = webHost.Services;
            owner.OnHostCreated(webHost);
        }
    }
}
