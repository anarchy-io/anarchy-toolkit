using Anarchy.Toolkit.Bootstrap.Extensions.Microsoft.Extensions.Hosting;
using Anarchy.Toolkit.Core.Exceptions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using System.Reflection;
using System.Text.RegularExpressions;

namespace Anarchy.Toolkit.Bootstrap.Aws.Extensions.Microsoft.Extensions.Configuration;

/// <summary>
/// AWS extension methods for <see cref="IConfigurationBuilder"/>.
/// </summary>
public static partial class AwsConfigurationBuilderExtensions
{
    /// <summary>
    /// Adds the AWS Systems Manager (SSM) Parameter Store as a configuration source when running in a remote environment.
    /// </summary>
    /// <remarks>
    /// <para>Does nothing when the environment is local (see
    /// <see cref="Anarchy.Toolkit.Bootstrap.Extensions.Microsoft.Extensions.Hosting.HostEnvironmentEnvExtensions.IsLocal"/>).</para>
    /// <para>The SSM path is read from the <c>PARAMETER_STORE_CONFIGURATION_PATH</c> environment variable. When it is
    /// not set, it is derived as <c>{parameterStorePathPrefix}/{workload}</c>, where <c>workload</c> is the entry
    /// assembly name (or <see cref="IHostEnvironment.ApplicationName"/>) without <paramref name="appNamePrefix"/> and
    /// with dots replaced by slashes; the derived value is then written back to that environment variable.</para>
    /// </remarks>
    /// <param name="builder">The configuration builder to augment.</param>
    /// <param name="environment">The host environment used to determine whether SSM should be enabled.</param>
    /// <param name="parameterStorePathPrefix">
    /// The root SSM path prefix (e.g. <c>/my-domain/</c>). The trailing workload segment is derived
    /// from the application/assembly name and appended to this prefix.
    /// </param>
    /// <param name="appNamePrefix">
    /// An optional application-name prefix (for example <c>MyCompany.</c>) that is stripped from the derived
    /// workload name before building the SSM path. When <c>null</c> or empty, no prefix is stripped.
    /// </param>
    /// <returns>The <see cref="IConfigurationBuilder"/> instance for fluent chaining.</returns>
    /// <exception cref="EmptyArgumentException">
    /// Thrown if <paramref name="parameterStorePathPrefix"/> is <see langword="null"/>, empty or whitespace.
    /// </exception>
    /// <example>
    /// <code language="csharp">
    /// // Entry assembly "MyCompany.Orders.Worker" → SSM path "/my-domain/Orders/Worker"
    /// builder.Configuration.AddAwsSystemsManagerParameterStore(builder.Environment, "/my-domain/", "MyCompany.");
    /// </code>
    /// </example>
    public static IConfigurationBuilder AddAwsSystemsManagerParameterStore(
        this IConfigurationBuilder builder,
        IHostEnvironment environment,
        string parameterStorePathPrefix,
        string? appNamePrefix = null) =>
        builder.AddAwsSystemsManagerParameterStore(environment, parameterStorePathPrefix, appNamePrefix, optional: false);

    /// <summary>
    /// Adds the AWS Systems Manager Parameter Store at the path derived from <paramref name="parameterStorePathPrefix"/>,
    /// as the overload without <paramref name="optional"/> does, choosing whether the source is optional and how often
    /// it reloads.
    /// </summary>
    /// <param name="builder">The configuration builder to augment.</param>
    /// <param name="environment">The host environment used to determine whether SSM should be enabled.</param>
    /// <param name="parameterStorePathPrefix">The root SSM path prefix; the workload segment is derived and appended.</param>
    /// <param name="appNamePrefix">An optional application-name prefix stripped from the derived workload name.</param>
    /// <param name="optional">Whether a missing path is tolerated.</param>
    /// <param name="reloadAfter">The interval between reloads, or <see langword="null"/> to disable reloading.</param>
    /// <returns>The <see cref="IConfigurationBuilder"/> instance for fluent chaining.</returns>
    /// <exception cref="EmptyArgumentException">
    /// Thrown if <paramref name="parameterStorePathPrefix"/> is <see langword="null"/>, empty or whitespace.
    /// </exception>
    public static IConfigurationBuilder AddAwsSystemsManagerParameterStore(
        this IConfigurationBuilder builder,
        IHostEnvironment environment,
        string parameterStorePathPrefix,
        string? appNamePrefix,
        bool optional,
        TimeSpan? reloadAfter = null)
    {
        if (string.IsNullOrWhiteSpace(parameterStorePathPrefix))
        {
            throw new EmptyArgumentException(nameof(parameterStorePathPrefix), "Parameter Store path prefix cannot be empty.");
        }

        if (environment.IsLocal())
        {
            return builder;
        }

        var parameterStoreConfigurationPath = Environment.GetEnvironmentVariable("PARAMETER_STORE_CONFIGURATION_PATH");

        if (string.IsNullOrWhiteSpace(parameterStoreConfigurationPath))
        {
            parameterStoreConfigurationPath =
                DeriveParameterStoreConfigurationPath(environment, parameterStorePathPrefix, appNamePrefix);
            Environment.SetEnvironmentVariable("PARAMETER_STORE_CONFIGURATION_PATH", parameterStoreConfigurationPath);
        }

        builder.AddSystemsManager(source => {
            source.Path = parameterStoreConfigurationPath;
            source.Optional = optional;
            source.ReloadAfter = reloadAfter;
        });

        return builder;
    }

    /// <summary>
    /// Adds the specified SSM Parameter Store paths as configuration sources in a remote environment.
    /// </summary>
    /// <remarks>
    /// <para>Paths are added in order, so later sources take precedence over earlier sources. No sources are added
    /// locally. This overload does not derive a path or implicitly use <c>PARAMETER_STORE_CONFIGURATION_PATH</c>.</para>
    /// <para>Each <c>${env:NAME}</c> placeholder is replaced with the named environment variable. If a variable is
    /// missing, empty or whitespace, the entire path is skipped when optional; otherwise an exception is thrown.</para>
    /// </remarks>
    /// <param name="builder">The configuration builder to augment.</param>
    /// <param name="environment">The host environment used to determine whether SSM should be enabled.</param>
    /// <param name="paths">The ordered SSM paths, optionally containing environment-variable placeholders.</param>
    /// <param name="optional">Whether the SSM sources and their environment-variable placeholders are optional.</param>
    /// <param name="reloadAfter">The interval between reloads, or <see langword="null"/> to disable reloading.</param>
    /// <returns>The <see cref="IConfigurationBuilder"/> instance for fluent chaining.</returns>
    /// <exception cref="MissingEnvironmentVariableException">A required placeholder variable is missing or empty.</exception>
    /// <exception cref="EmptyArgumentException">A path is empty or whitespace.</exception>
    public static IConfigurationBuilder AddAwsSystemsManagerParameterStore(
        this IConfigurationBuilder builder,
        IHostEnvironment environment,
        IEnumerable<string> paths,
        bool optional = false,
        TimeSpan? reloadAfter = null)
    {
        if (environment.IsLocal())
        {
            return builder;
        }

        ArgumentNullException.ThrowIfNull(paths);

        var resolvedPaths = new List<string>();
        foreach (var path in paths)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new EmptyArgumentException(nameof(paths), "Parameter Store paths cannot be empty.");
            }

            var missingVariable = false;
            var resolvedPath = EnvironmentPlaceholderRegex().Replace(path, match => {
                var name = match.Groups[1].Value;
                var value = Environment.GetEnvironmentVariable(name);
                if (!string.IsNullOrWhiteSpace(value))
                {
                    return value;
                }

                if (!optional)
                {
                    throw new MissingEnvironmentVariableException(name);
                }

                missingVariable = true;
                return string.Empty;
            });

            if (!missingVariable)
            {
                resolvedPaths.Add(resolvedPath);
            }
        }

        foreach (var path in resolvedPaths)
        {
            builder.AddSystemsManager(source => {
                source.Path = path;
                source.Optional = optional;
                source.ReloadAfter = reloadAfter;
            });
        }

        return builder;
    }

    private static string DeriveParameterStoreConfigurationPath(
        IHostEnvironment environment,
        string parameterStorePathPrefix,
        string? appNamePrefix)
    {
        var applicationName = Assembly.GetEntryAssembly()?.GetName().Name ?? environment.ApplicationName;

        var workloadName = !string.IsNullOrEmpty(appNamePrefix)
                           && applicationName.StartsWith(appNamePrefix, StringComparison.Ordinal)
            ? applicationName[appNamePrefix.Length..]
            : applicationName;

        var prefix = parameterStorePathPrefix.EndsWith('/')
            ? parameterStorePathPrefix
            : parameterStorePathPrefix + "/";

        return $"{prefix}{workloadName.Replace('.', '/')}";
    }

    [GeneratedRegex(@"\$\{env:([^}]+)\}", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex EnvironmentPlaceholderRegex();
}
