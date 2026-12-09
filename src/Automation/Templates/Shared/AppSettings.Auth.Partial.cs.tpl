using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration.Api;
using System.ComponentModel.DataAnnotations;

namespace {{InfrastructureNamespace}}.Entity.Configuration;

/// <summary>
/// Adds the authentication service capability when an API or UI is scaffolded into a solution that shares its settings.
/// </summary>
public sealed partial class AppSettings : IAuthServiceAppSettings
{
    /// <summary>
    /// The authentication service APIs validate tokens against; configuration can override these starter values.
    /// </summary>
    [Required]
    public AuthServiceSettings AuthService { get; init; } = new()
    {
        Host = new Uri("https://auth.example.local/"),
        ClientId = "api",
        ClientSecretName = "api-client-secret"
    };
}
