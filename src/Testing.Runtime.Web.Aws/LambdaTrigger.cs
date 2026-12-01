namespace Anarchy.Toolkit.Testing.Runtime.Web.Aws;

/// <summary>The AWS service that invokes a Lambda web entry point.</summary>
public enum LambdaTrigger
{
    /// <summary>API Gateway REST API, or HTTP API with payload format 1.0.</summary>
    RestApi,

    /// <summary>API Gateway HTTP API with payload format 2.0.</summary>
    HttpApiV2,

    /// <summary>Application Load Balancer.</summary>
    ApplicationLoadBalancer
}
