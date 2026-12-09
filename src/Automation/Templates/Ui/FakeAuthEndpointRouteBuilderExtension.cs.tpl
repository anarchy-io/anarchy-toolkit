using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace {{FakeAuthNamespace}};

/// <summary>
/// A fake OAuth token endpoint, so the UI's login works without an auth service. It accepts any client credentials and
/// issues opaque tokens nothing validates; only local environments sign in against it.
/// </summary>
/// <remarks>
/// Not authentication: you are responsible for implementing your own. Point <c>AuthServiceBaseUrl</c> at your OAuth service (it must issue
/// client-credentials tokens at <c>connect/token</c>) and delete this file.
/// </remarks>
public static class FakeAuthEndpointRouteBuilderExtension
{
    /// <summary>The fake auth service's base URL: this host's local HTTPS port.</summary>
    public static readonly Uri BaseUrl = new("https://localhost:{{HttpsPort}}/fake/auth/");

    extension(IEndpointRouteBuilder endpoints)
    {
        public IEndpointRouteBuilder MapFakeAuthEndpoints()
        {
            endpoints.MapPost("fake/auth/connect/token", IssueToken)
                .AllowAnonymous()
                .DisableAntiforgery()
                .ExcludeFromDescription();

            return endpoints;
        }
    }

    private static IResult IssueToken(
        [FromForm(Name = "client_id")] string? clientId,
        [FromForm(Name = "client_secret")] string? clientSecret)
    {
        return string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret)
            ? Results.Json(
                new { error = "invalid_client" },
                statusCode: StatusCodes.Status401Unauthorized)
            : Results.Json(new Dictionary<string, object>
            {
                ["access_token"] = "fake-" + Guid.NewGuid().ToString("N"),
                ["token_type"] = "Bearer",
                ["expires_in"] = 3600
            });
    }
}
