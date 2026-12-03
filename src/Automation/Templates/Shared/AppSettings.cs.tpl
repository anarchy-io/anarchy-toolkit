using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration;
using System.ComponentModel.DataAnnotations;

namespace {{InfrastructureNamespace}}.Entity.Configuration;

/// <summary>
/// The settings every application of the solution binds from the shared <c>appsettings*.json</c> files of the
/// Bootstrap library. Implement further capability interfaces (e.g. <c>IAuthServiceAppSettings</c>) as needed.
/// </summary>
public sealed partial class AppSettings : IAppSettings
{
    /// <summary>
    /// The OAuth service UI users sign in against with their client credentials.
    /// </summary>
    [Required] public Uri AuthServiceBaseUrl { get; init; } = new("https://auth.example.local/");

    /// <summary>
    /// The scope a UI requests at login; empty grants every scope allowed for the client.
    /// </summary>
    public string? Scope { get; init; }
}
