using Anarchy.Toolkit.Bootstrap.Extensions.Microsoft.Extensions.Hosting;
using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration.Api;
using Anarchy.Toolkit.Runtime.Web.Entity.Security;
using Anarchy.Toolkit.Runtime.Web.Extensions.Microsoft.AspNetCore.Authorization;
using Anarchy.Toolkit.Runtime.Web.Service.Host.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;

namespace Anarchy.Toolkit.Runtime.Web.Extensions.Microsoft.Extensions.DependencyInjection;

/// <summary>
/// <see cref="IServiceCollection"/> extensions that register the toolkit web services (authentication,
/// authorization, response compression and UI services).
/// </summary>
public static partial class ServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Registers JWT bearer authentication. Remotely the token is validated against the
        /// configured auth authority; locally an unsigned JWT handler is used for development.
        /// </summary>
        /// <remarks>
        /// Builds <see cref="ToolkitJwtOptions"/> with <c>Authority = AuthService.Host</c>, applies
        /// <paramref name="configure"/>, then calls <see cref="AddToolkitLocalAuthentication"/> when
        /// <see cref="ToolkitJwtOptions.AllowUnsignedTokens"/> is <see langword="true"/> (or <see langword="null"/> in a
        /// local environment) and <see cref="AddToolkitJwtAuthentication"/> otherwise. With the default options the
        /// remote audience is not validated and local tokens are read <b>without signature validation</b>.
        /// </remarks>
        /// <param name="appSettings">Auth service settings providing the OAuth authority (<c>AuthService.Host</c>).</param>
        /// <param name="environment">The host environment; selects the local or remote handler by default.</param>
        /// <param name="configure">Optionally changes the options (audiences, issuers, scheme, events, unsigned tokens).</param>
        /// <returns>The service collection, for chaining.</returns>
        public IServiceCollection AddToolkitAuthentication(IAuthServiceAppSettings appSettings,
                                                           IHostEnvironment environment,
                                                           Action<ToolkitJwtOptions>? configure = null)
        {
            ArgumentNullException.ThrowIfNull(appSettings);
            ArgumentNullException.ThrowIfNull(environment);

            var options = BuildJwtOptions(jwt => {
                jwt.Authority = appSettings.AuthService.Host.ToString();
                configure?.Invoke(jwt);
            });

            return options.AllowUnsignedTokens ?? environment.IsLocal()
                ? services.AddLocalAuthentication(options)
                : services.AddJwtAuthentication(options);
        }

        /// <summary>
        /// Registers JWT bearer authentication validating signed tokens against <see cref="ToolkitJwtOptions.Authority"/>.
        /// </summary>
        /// <remarks>
        /// HTTPS metadata is required only for <c>https</c> authorities; the audience is validated only when
        /// <see cref="ToolkitJwtOptions.ValidAudiences"/> is set; <see cref="ToolkitJwtOptions.ValidIssuers"/> adds
        /// accepted issuers; the events are <c>JwtBearerEventsBuilder.Build(ConfigureEvents)</c>.
        /// </remarks>
        /// <param name="configure">Sets the options.</param>
        /// <returns>The service collection, for chaining.</returns>
        public IServiceCollection AddToolkitJwtAuthentication(Action<ToolkitJwtOptions>? configure = null)
        {
            return services.AddJwtAuthentication(BuildJwtOptions(configure));
        }

        /// <summary>
        /// Registers <see cref="UnsignedJwtAuthenticationHandler"/>, which reads bearer tokens <b>without signature
        /// validation</b>. Calling it is the explicit opt-in: use it for local development and tests only.
        /// </summary>
        /// <param name="configure">Sets the options; <see cref="ToolkitJwtOptions.ValidAudiences"/> is still enforced.</param>
        /// <returns>The service collection, for chaining.</returns>
        public IServiceCollection AddToolkitLocalAuthentication(Action<ToolkitJwtOptions>? configure = null)
        {
            return services.AddLocalAuthentication(BuildJwtOptions(configure));
        }

        /// <summary>
        /// Configures the generic Admin/Read/Write authorization policies.
        /// Scope strings are supplied by the consumer (no domain scopes are hardcoded).
        /// </summary>
        /// <param name="readScope">Scope granting read access.</param>
        /// <param name="writeScope">Scope granting write access.</param>
        /// <param name="adminScope">Scope granting admin access (also satisfies read and write).</param>
        /// <returns>The service collection, for chaining.</returns>
        /// <example>
        /// <code language="csharp">
        /// services.SetupAuthorization("my-api.read", "my-api.write", "my-api.admin");
        ///
        /// [Authorize(Policy = ApiAccess.Policy.Read)]
        /// public class OrdersController : ControllerBase { }
        /// </code>
        /// </example>
        public IServiceCollection SetupAuthorization(string readScope,
                                                     string writeScope,
                                                     string adminScope)
        {
            return services
                    .AddAuthorization(options => {
                        options.AddPolicy(ApiAccess.Policy.Admin, p => p.RequireScope(adminScope));
                        options.AddPolicy(ApiAccess.Policy.Read, p => p.RequireScope(adminScope, readScope));
                        options.AddPolicy(ApiAccess.Policy.Write, p => p.RequireScope(adminScope, writeScope));
                    })
                ;
        }

        private IServiceCollection AddJwtAuthentication(ToolkitJwtOptions jwt)
        {
            services
                .AddAuthentication(jwt.SchemeName)
                .AddJwtBearer(jwt.SchemeName, options => {
                    options.Authority = jwt.Authority;
                    options.RequireHttpsMetadata =
                        Uri.TryCreate(jwt.Authority, UriKind.Absolute, out var authority) &&
                        authority.Scheme == Uri.UriSchemeHttps;
                    options.Events = JwtBearerEventsBuilder.Build(jwt.ConfigureEvents);
                    options.TokenValidationParameters = BuildValidationParameters(jwt);
                });

            return services;
        }

        private IServiceCollection AddLocalAuthentication(ToolkitJwtOptions jwt)
        {
            services
                .AddAuthentication(jwt.SchemeName)
                .AddScheme<JwtBearerOptions, UnsignedJwtAuthenticationHandler>(
                    jwt.SchemeName,
                    options => {
                        options.Authority = jwt.Authority;
                        options.RequireHttpsMetadata = false; // Not required for local dev
                        options.Events = JwtBearerEventsBuilder.Build(jwt.ConfigureEvents);
                        options.TokenValidationParameters = BuildValidationParameters(jwt);
                    });

            return services;
        }
    }

    private static ToolkitJwtOptions BuildJwtOptions(Action<ToolkitJwtOptions>? configure)
    {
        var options = new ToolkitJwtOptions();
        configure?.Invoke(options);
        return options;
    }

    private static TokenValidationParameters BuildValidationParameters(ToolkitJwtOptions jwt)
    {
        return new TokenValidationParameters {
            ValidateAudience = jwt.ValidAudiences.Count > 0,
            ValidAudiences = jwt.ValidAudiences.Count > 0 ? jwt.ValidAudiences.ToArray() : null,
            ValidIssuers = jwt.ValidIssuers.Count > 0 ? jwt.ValidIssuers.ToArray() : null
        };
    }
}
