using Anarchy.Toolkit.Core.Exceptions;

namespace Anarchy.Toolkit.Runtime.Aws.Host.Exceptions;

/// <summary>
/// Thrown by a message handler when retrying the message cannot succeed (an unknown event type, an invalid payload, an
/// entity in a final state...). <see cref="SqsLambdaJobEntryPointBase{TJobStartup}"/> logs it as an error and
/// acknowledges the message, so it is not redelivered and never reaches the dead-letter queue.
/// </summary>
/// <param name="reason">Why the message can never be processed; it reaches the logs, so leave out secrets and personal data.</param>
/// <param name="innerException">The exception that caused this one, if any.</param>
public class NonRetryableMessageException(string reason, Exception? innerException = null)
    : InvalidStateException($"The message cannot be processed and must not be retried: {reason}", innerException)
{
    /// <summary>
    /// Gets why the message can never be processed.
    /// </summary>
    public string Reason { get; } = reason;
}
