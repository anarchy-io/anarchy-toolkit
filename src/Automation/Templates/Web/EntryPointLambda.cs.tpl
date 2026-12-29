using {{Namespace}}.Composition;
using Anarchy.Toolkit.Runtime.Web.Aws;
{{Usings}}
namespace {{Namespace}};

/// <summary>
/// Lambda handlers: <c>{{Namespace}}::{{Namespace}}.EntryPointLambda::RestApiHandlerAsync</c>,
/// <c>{{Namespace}}::{{Namespace}}.EntryPointLambda::HttpApiV2HandlerAsync</c>, or
/// <c>{{Namespace}}::{{Namespace}}.EntryPointLambda::AlbHandlerAsync</c>.
/// </summary>
/// <remarks>
/// The Toolkit Lambda base builds the web host and runs the same Startup composition as the local entry point.
/// Add application services and any required ICoreTelemetry/IAppSettings registrations in Startup, not in this handler.
/// </remarks>
public {{Sealed}}class EntryPointLambda : AwsWebAppMultiTriggerEntryPointBase<{{Startup}}>
{{{Body}}}
