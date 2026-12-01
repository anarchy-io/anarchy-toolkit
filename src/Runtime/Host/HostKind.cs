namespace Anarchy.Toolkit.Runtime.Host;

/// <summary>
/// The kind of host an application runs in, registered by each toolkit entry point through
/// <see cref="IAppHostContext"/> so one startup shared by several hosts can register host-specific services.
/// </summary>
public enum HostKind
{
    /// <summary>A self-hosted web application (<c>WebAppEntryPoint.RunWebHost</c>).</summary>
    Web,

    /// <summary>A web application run as a container process (<c>WebAppEntryPoint.RunContainerWebHost</c>).</summary>
    Container,

    /// <summary>A web application hosted as an AWS Lambda function (<c>AwsWebAppEntryPointBase</c>).</summary>
    Lambda,

    /// <summary>A job hosted as an AWS Lambda function (<c>LambdaJobEntryPointBase</c>).</summary>
    LambdaJob,

    /// <summary>A job (<see cref="JobEntryPointBase{TJobStartup}"/>).</summary>
    Job,

    /// <summary>A long-running worker (<see cref="WorkerEntryPointBase{TJobStartup}"/>).</summary>
    Worker
}
