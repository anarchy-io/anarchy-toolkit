namespace {{Namespace}};

/// <summary>
/// Entry point for a separate Lambda function invoked in response streaming mode, for example
/// <c>{{Namespace}}::{{Namespace}}.EntryPointLambdaStreaming::HttpApiV2HandlerAsync</c> for a function URL.
/// </summary>
public sealed class EntryPointLambdaStreaming : EntryPointLambda
{
    protected override bool ResponseStreaming => true;
}
