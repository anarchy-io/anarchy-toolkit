using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration;
using Microsoft.Extensions.Hosting;

namespace Anarchy.Toolkit.Bootstrap.Extensions.Microsoft.Extensions.Hosting;

/// <summary>
/// Extension members for <see cref="IHostEnvironment"/> that understand the toolkit's environments
/// (<see cref="AppEnvironments"/>) and distinguish local from remote (deployed) execution.
/// </summary>
/// <example>
/// <code language="csharp">
/// if (environment.IsLocal())
/// {
///     // use local fakes
/// }
/// </code>
/// </example>
public static class HostEnvironmentEnvExtensions
{
    /// <param name="hostEnvironment">The host environment to inspect.</param>
    extension(IHostEnvironment hostEnvironment)
    {
        /// <summary>
        /// Determines whether the environment is local under the options attached to this environment
        /// (<see cref="AppEnvironments.Attach"/>), or else the process-wide policy. By default only
        /// <see cref="AppEnvironments.Development"/> and <see cref="AppEnvironments.Local"/> are local;
        /// <see cref="AppEnvironments.Development"/> is always local.
        /// </summary>
        /// <returns><see langword="true"/> when running locally.</returns>
        public bool IsLocal()
        {
            return AppEnvironments.IsLocal(hostEnvironment);
        }

        /// <summary>
        /// Determines whether the environment is not local under the attached options or, without them, the
        /// process-wide policy. Unknown names are remote by default.
        /// </summary>
        /// <returns><see langword="true"/> when running in a remote environment.</returns>
        public bool IsRemote()
        {
            return !AppEnvironments.IsLocal(hostEnvironment);
        }

        /// <summary>
        /// Determines whether the environment is <see cref="AppEnvironments.Testing"/>.
        /// </summary>
        /// <returns><see langword="true"/> for the Testing environment.</returns>
        public bool IsTesting()
        {
            return hostEnvironment.IsEnvironment(AppEnvironments.Testing);
        }

        /// <summary>
        /// Determines whether the environment is <see cref="AppEnvironments.Acceptance"/>.
        /// </summary>
        /// <returns><see langword="true"/> for the Acceptance environment.</returns>
        public bool IsAcceptance()
        {
            return hostEnvironment.IsEnvironment(AppEnvironments.Acceptance);
        }
    }
}
