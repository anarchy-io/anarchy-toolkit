using Anarchy.Toolkit.Runtime.Web.Service.Host.Middleware;

namespace Anarchy.Toolkit.Runtime.Web.Extensions.Microsoft.AspNetCore.Builder;

public static partial class ApplicationBuilderExtensions
{
    private const string HealthEndpointsAddedKey = "Anarchy.Toolkit.Runtime.Web.HealthEndpointsAdded";

    extension(IApplicationBuilder app)
    {
        /// <summary>
        /// Serves the toolkit health endpoints (<c>/health/instance</c>, <c>/health/services</c> and
        /// <c>/health/status</c> by default, see <c>HealthEndpointOptions</c>) through
        /// <see cref="HealthEndpointsMiddleware"/>. Adding it twice to the same pipeline has no further effect.
        /// </summary>
        /// <remarks>
        /// Place it before <c>UseHttpsRedirection</c>, routing, authentication and authorization: load balancers
        /// probe over plain HTTP without credentials, and the endpoints are anonymous by design. The toolkit calls it
        /// from <c>UseToolkitHostRestApi</c> (plain web and Lambda hosts) and from the container entry point.
        /// Health probes are therefore not logged by <c>LoggingMiddleware</c>.
        /// </remarks>
        /// <returns>The application builder, for chaining.</returns>
        public IApplicationBuilder UseToolkitHealthEndpoints()
        {
            if (app.Properties.ContainsKey(HealthEndpointsAddedKey))
            {
                return app;
            }

            app.Properties[HealthEndpointsAddedKey] = true;

            return app.UseMiddleware<HealthEndpointsMiddleware>();
        }
    }
}
