using Anarchy.Toolkit.Runtime.Cli.Command;
using Anarchy.Toolkit.Runtime.Cli.Service;
using Anarchy.Toolkit.Runtime.Cli.Wizard;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Spectre.Console;

namespace Anarchy.Toolkit.Runtime.Cli.Extensions.Microsoft.Extensions.DependencyInjection;

/// <summary>
/// <see cref="IServiceCollection"/> extensions to compose a command-line application.
/// </summary>
/// <example>
/// <code language="csharp">
/// services.AddCli(new CliApplicationOptions("my-tool"))
///     .AddCliCommand&lt;GreetCommand&gt;();
/// </code>
/// </example>
public static class ServiceCollectionExtensions
{
    /// <param name="services">The service collection to register into.</param>
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Registers the <see cref="CliApplication"/> and its <paramref name="options"/> (replacing earlier options),
        /// plus <see cref="AnsiConsole.Console"/> as <see cref="IAnsiConsole"/> and <see cref="SpectreWizardPrompter"/>
        /// as <see cref="IWizardPrompter"/> unless already registered.
        /// </summary>
        /// <param name="options">How the application presents itself.</param>
        /// <returns>The service collection, for chaining.</returns>
        public IServiceCollection AddCli(CliApplicationOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);
            services.Replace(ServiceDescriptor.Singleton(options));
            services.TryAddSingleton(AnsiConsole.Console);
            services.TryAddSingleton<IWizardPrompter, SpectreWizardPrompter>();
            services.TryAddSingleton<CliApplication>();
            return services;
        }

        /// <summary>
        /// Registers <typeparamref name="TCommand"/> as an <see cref="ICliCommand"/>; registering the same type twice
        /// has no effect.
        /// </summary>
        /// <typeparam name="TCommand">The command type.</typeparam>
        /// <returns>The service collection, for chaining.</returns>
        public IServiceCollection AddCliCommand<TCommand>() where TCommand : class, ICliCommand
        {
            services.TryAddEnumerable(ServiceDescriptor.Singleton<ICliCommand, TCommand>());
            return services;
        }
    }
}
