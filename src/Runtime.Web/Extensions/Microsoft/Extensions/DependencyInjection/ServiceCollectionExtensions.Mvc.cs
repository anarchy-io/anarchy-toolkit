using Anarchy.Toolkit.Infrastructure.Http.Common;
using Anarchy.Toolkit.Runtime.Web.Presentation.Converter.Json;
using Anarchy.Toolkit.Runtime.Web.Service.Host.ExceptionHandling;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Anarchy.Toolkit.Runtime.Web.Extensions.Microsoft.Extensions.DependencyInjection;

public static partial class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="DefaultExceptionResponseMapper"/> as the <see cref="IExceptionResponseMapper"/> (with
    /// <c>TryAdd</c>) and the <see cref="ExceptionHandlingOptions"/>.
    /// </summary>
    /// <remarks>Called by <c>WebAppStartupBase.ConfigureServices</c>; repeated calls only add configuration.</remarks>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Optionally changes the options.</param>
    /// <returns>The service collection, for chaining.</returns>
    public static IServiceCollection AddToolkitExceptionHandling(this IServiceCollection services,
                                                                 Action<ExceptionHandlingOptions>? configure = null)
    {
        services.AddOptions<ExceptionHandlingOptions>();
        if (configure is not null)
        {
            services.Configure(configure);
        }

        services.TryAddSingleton<IExceptionResponseMapper>(provider => new DefaultExceptionResponseMapper(
            provider.GetRequiredService<IOptions<ExceptionHandlingOptions>>().Value,
            provider.GetService<IHostEnvironment>()));

        return services;
    }

    /// <summary>Adds the MVC controllers.</summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The MVC builder, for <see cref="AddToolkitNewtonsoft"/> and <see cref="AddToolkitJsonOptions"/>.</returns>
    public static IMvcBuilder AddToolkitControllers(this IServiceCollection services)
    {
        return services.AddControllers();
    }

    /// <summary>Adds Newtonsoft.Json with the toolkit's <see cref="MultiCasePropertyNamesContractResolver"/>.</summary>
    /// <param name="builder">The MVC builder.</param>
    /// <returns>The MVC builder, for chaining.</returns>
    public static IMvcBuilder AddToolkitNewtonsoft(this IMvcBuilder builder)
    {
        return builder.AddNewtonsoftJson(options =>
            options.SerializerSettings.ContractResolver = new MultiCasePropertyNamesContractResolver());
    }

    /// <summary>
    /// Configures System.Text.Json without a naming policy and with the toolkit converters of
    /// <c>Anarchy.Toolkit.Runtime.Web.Presentation.Converter.Json</c>.
    /// </summary>
    /// <param name="builder">The MVC builder.</param>
    /// <returns>The MVC builder, for chaining.</returns>
    public static IMvcBuilder AddToolkitJsonOptions(this IMvcBuilder builder)
    {
        return builder.AddJsonOptions(options => {
            options.JsonSerializerOptions.PropertyNamingPolicy = null;
            options.JsonSerializerOptions.Converters.Add(new DescribableEnumJsonConverter());
            options.JsonSerializerOptions.Converters.Add(new NullableDateTimeOffsetJsonConverter());
            options.JsonSerializerOptions.Converters.Add(new NullableFloatJsonConverter());
            options.JsonSerializerOptions.Converters.Add(new NullableIntJsonConverter());
            options.JsonSerializerOptions.Converters.Add(new NullableLongJsonConverter());
            options.JsonSerializerOptions.Converters.Add(new NullableStringJsonConverter());
        });
    }
}
