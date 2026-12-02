using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Core.Telemetry.Extensions.System;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace {{Namespace}}.Presentation.Controller;

[Route("ping")]
[Produces("application/json")]
public sealed class PingController(AppTelemetry telemetry) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    public IActionResult Ping()
    {
        telemetry.LogInformation(this.CalledFrom(), "Ping");
        return Ok(new { message = "pong" });
    }
}
