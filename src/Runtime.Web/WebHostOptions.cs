namespace Anarchy.Toolkit.Runtime.Web;

/// <summary>
/// Options for <see cref="WebAppEntryPoint.RunWebHost{TStartup}(string[], WebHostOptions, Action{IWebHostBuilder})"/>.
/// The defaults keep the existing behaviour.
/// </summary>
public class WebHostOptions
{
    /// <summary>The HTTP port Kestrel listens on at <c>localhost</c>. Defaults to <c>5000</c>.</summary>
    public int PortInsecure { get; set; } = 5000;

    /// <summary>The HTTPS port Kestrel listens on at <c>localhost</c>. Defaults to <c>5001</c>.</summary>
    public int PortSecure { get; set; } = 5001;
}
