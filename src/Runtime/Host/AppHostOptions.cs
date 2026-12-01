namespace Anarchy.Toolkit.Runtime.Host;

/// <summary>
/// Options for the hosts built by <see cref="AppHostBuilder"/>. The defaults keep the existing behaviour.
/// </summary>
public class AppHostOptions
{
    /// <summary>
    /// Whether worker hosts enable systemd integration (<c>UseSystemd</c>). Defaults to <see langword="true"/>;
    /// outside systemd (for example on ECS) it is a no-op. Job hosts never use systemd.
    /// </summary>
    public bool UseSystemd { get; set; } = true;
}
