using System.Net;

namespace Anarchy.Toolkit.Runtime.Web;

/// <summary>
/// Options for <see cref="WebAppEntryPoint.RunContainerWebHost{TStartup}(string[], Action{WebApplicationBuilder}, Action{IConfigurationBuilder, IHostEnvironment}, ContainerWebHostOptions)"/>.
/// The defaults keep the existing behaviour.
/// </summary>
public class ContainerWebHostOptions
{
    /// <summary>
    /// The HTTP port the container listens on. When <see langword="null"/> (the default), the <c>PORT</c>
    /// environment variable is used, or else <c>3000</c>.
    /// </summary>
    public int? Port { get; set; }

    /// <summary>
    /// The proxies trusted to set forwarded headers. When both this and <see cref="KnownIPNetworks"/> are empty (the
    /// default), forwarded headers are honoured from any proxy, as suits a container behind a load balancer in a
    /// trusted private network.
    /// </summary>
    public IList<IPAddress> KnownProxies { get; } = [];

    /// <summary>
    /// The networks trusted to set forwarded headers. See <see cref="KnownProxies"/> for the default.
    /// </summary>
    public IList<System.Net.IPNetwork> KnownIPNetworks { get; } = [];
}
