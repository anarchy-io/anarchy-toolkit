using Microsoft.AspNetCore.Http;

namespace Anarchy.Toolkit.Runtime.Workers.Service.Health.SelfHost;

internal static class DefaultRequestHandler
{
    public static Task HandleRequestAsync(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return Task.CompletedTask;
    }
}
