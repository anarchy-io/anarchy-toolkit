namespace Anarchy.Toolkit.Runtime.Web.Service.Host.Middleware;

/// <summary>
/// A REST middleware step contributed by a module, applied by <c>UseToolkitRestPipelineSteps</c> just before
/// <c>OnBeforeEndpoints</c> (after routing, authentication, authorization, request logging and exception handling).
/// </summary>
/// <param name="Configure">Adds the step's middleware to the pipeline.</param>
public sealed record ToolkitRestPipelineStep(Action<IApplicationBuilder> Configure);
