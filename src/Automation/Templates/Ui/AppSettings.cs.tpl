using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration;
using System.ComponentModel.DataAnnotations;

namespace {{SettingsNamespace}};

public sealed class AppSettings : IAppSettings
{
    /// <summary>
    /// The OAuth service users sign in against with their client credentials outside local environments; locally,
    /// the fake in <c>{{FakeAuthLocation}}</c> stands in for it.
    /// </summary>
    [Required] public Uri AuthServiceBaseUrl { get; init; } = new("https://auth.example.local/");

    /// <summary>
    /// The scope requested at login; empty grants every scope allowed for the client.
    /// </summary>
    public string? Scope { get; init; }
}
