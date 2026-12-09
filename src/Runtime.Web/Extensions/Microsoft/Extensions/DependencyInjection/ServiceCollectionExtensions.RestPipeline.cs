using Anarchy.Toolkit.Runtime.Web.Service.Host.Middleware;

namespace Anarchy.Toolkit.Runtime.Web.Extensions.Microsoft.Extensions.DependencyInjection;

public static partial class ServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Adds a REST middleware step that runs just before the endpoints, after routing, authentication,
        /// authorization, request logging and exception handling, and before the startup's <c>OnBeforeEndpoints</c>.
        /// </summary>
        /// <remarks>
        /// Registered with plain <c>Add</c>: every call adds a step, and steps run in registration order.
        /// REST pipelines only (<c>UseToolkitMiddlewaresRest</c>); the UI pipeline does not apply them.
        /// </remarks>
        /// <param name="configure">Adds the step's middleware to the pipeline.</param>
        /// <returns>The service collection, for chaining.</returns>
        public IServiceCollection AddToolkitRestPipelineStep(Action<IApplicationBuilder> configure)
        {
            ArgumentNullException.ThrowIfNull(configure);

            return services.AddSingleton(new ToolkitRestPipelineStep(configure));
        }
    }
}
