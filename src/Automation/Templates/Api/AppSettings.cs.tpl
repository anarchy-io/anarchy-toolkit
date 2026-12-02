using Anarchy.Toolkit.Bootstrap.Infrastructure.Entity.Configuration.Api;
using System.ComponentModel.DataAnnotations;

namespace {{SettingsNamespace}};

public sealed class AppSettings : IAuthServiceAppSettings
{
    [Required] public AuthServiceSettings AuthService { get; init; } = default!;
}
