namespace Anarchy.Toolkit.Core.Health.Endpoints;

/// <summary>The three toolkit health endpoints.</summary>
public enum HealthEndpoint
{
    /// <summary><see cref="HealthEndpointOptions.InstancePath"/>.</summary>
    Instance,

    /// <summary><see cref="HealthEndpointOptions.ServicesPath"/>.</summary>
    Services,

    /// <summary><see cref="HealthEndpointOptions.StatusPath"/>.</summary>
    Status,
}
