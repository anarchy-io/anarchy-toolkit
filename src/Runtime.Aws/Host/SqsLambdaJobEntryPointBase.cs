using Amazon.Lambda.Core;
using Amazon.Lambda.SQSEvents;
using Anarchy.Toolkit.Core.Messaging.Abstractions.Entity.MessageBroker;
using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Infrastructure.CorrelationId.Core.Entity;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Extensions.Core.Messaging.Abstractions.Entity.MessageBroker;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Helpers.MessageBroker;
using Anarchy.Toolkit.Runtime.Aws.Host.Exceptions;
using Anarchy.Toolkit.Runtime.Host;
using Microsoft.Extensions.DependencyInjection;

namespace Anarchy.Toolkit.Runtime.Aws.Host;

/// <summary>
/// Base entry point for AWS Lambda functions triggered by an SQS queue: handles the records one by one and reports only
/// the failed ones, so SQS redelivers those and deletes the rest.
/// </summary>
/// <remarks>
/// <para><b>Requires <c>ReportBatchItemFailures</c></b> in the <c>FunctionResponseTypes</c> of the event source mapping.
/// Without it Lambda ignores the response and deletes the whole batch, failed messages included.</para>
/// <para>The batch runs through <see cref="LambdaJobEntryPointBase{TJobStartup}.InvokeAsync"/>, with one service scope
/// for all its records, the optional heartbeat and the metrics flush. A failed record does not fail the invocation, so
/// the heartbeat's <c>end</c> beat is still tagged <c>success=true</c>. Create a scope per message in the handler when
/// scoped services must not be shared between records.</para>
/// <para>Each record is mapped with <see cref="InboundMessageMapper"/> and handled inside its correlation scope, using
/// the registered <see cref="CorrelationIdOptions"/> or the defaults. The outcome of a record is:</para>
/// <list type="bullet">
/// <item><description>Handled: acknowledged.</description></item>
/// <item><description><see cref="NonRetryableMessageException"/>: logged as an error and acknowledged.</description></item>
/// <item><description>Any other exception, a mapping failure and an <see cref="OperationCanceledException"/> included:
/// logged as an error and reported as failed. A cancelled record was not processed, so it is never acknowledged; the
/// remaining records are still attempted.</description></item>
/// </list>
/// <para><b>FIFO queues are not fully supported</b>: the records after a failed one are still handled, while AWS requires
/// stopping at the first failure and reporting the unprocessed records too. A redelivered message can therefore be
/// handled after later messages of its group. Use a batch size of 1 when the order matters.</para>
/// </remarks>
/// <typeparam name="TJobStartup">The startup type used to configure services.</typeparam>
/// <example>
/// <code language="csharp">
/// public sealed class EntryPointLambda : SqsLambdaJobEntryPointBase&lt;Startup&gt;
/// {
///     protected override Task HandleMessageAsync(
///         IServiceProvider services, InboundMessage message, ILambdaContext context) =>
///         services.GetRequiredService&lt;IOrderHandler&gt;().HandleAsync(message);
/// }
/// </code>
/// </example>
public abstract class SqsLambdaJobEntryPointBase<TJobStartup> : LambdaJobEntryPointBase<TJobStartup>
    where TJobStartup : class, IStartup
{
    private static readonly CallSite HandleCallSite = new("SqsLambdaJobEntryPoint", nameof(HandleAsync));

    /// <summary>
    /// The Lambda function handler: handles every record of the batch, in order.
    /// </summary>
    /// <param name="sqsEvent">The batch received from SQS.</param>
    /// <param name="context">The invocation's Lambda context.</param>
    /// <returns>The message ids to redeliver; empty when every record was acknowledged.</returns>
    /// <exception cref="ArgumentNullException">
    /// An argument or the event's record list is null. Failing the invocation keeps the batch in the queue, whereas an
    /// empty response would acknowledge it.
    /// </exception>
    public async Task<SQSBatchResponse> HandleAsync(SQSEvent sqsEvent, ILambdaContext context)
    {
        ArgumentNullException.ThrowIfNull(sqsEvent);
        ArgumentNullException.ThrowIfNull(sqsEvent.Records);
        ArgumentNullException.ThrowIfNull(context);

        var telemetry = App.Services.GetService<AppTelemetry>() ?? AppTelemetry.Null;
        var correlationOptions = App.Services.GetService<CorrelationIdOptions>() ?? new CorrelationIdOptions();
        var failures = new List<SQSBatchResponse.BatchItemFailure>();

        await InvokeAsync(async services => {
            foreach (var record in sqsEvent.Records)
            {
                if (!await TryProcessAsync(services, record, context, telemetry, correlationOptions))
                {
                    failures.Add(new SQSBatchResponse.BatchItemFailure { ItemIdentifier = record.MessageId });
                }
            }
        });

        return new SQSBatchResponse(failures);
    }

    /// <summary>
    /// Handles one message, inside its correlation scope. Completing acknowledges the message; throw
    /// <see cref="NonRetryableMessageException"/> to acknowledge a message that can never succeed, or any other
    /// exception to have it redelivered.
    /// </summary>
    /// <param name="services">The services of the invocation's scope, shared by every message of the batch.</param>
    /// <param name="message">The mapped message.</param>
    /// <param name="context">The invocation's Lambda context, e.g. to derive a timeout from its remaining time.</param>
    /// <returns>A task that completes when the message has been handled.</returns>
    protected abstract Task HandleMessageAsync(IServiceProvider services, InboundMessage message, ILambdaContext context);

    /// <returns>Whether to acknowledge the record.</returns>
    private async Task<bool> TryProcessAsync(IServiceProvider services, SQSEvent.SQSMessage record, ILambdaContext context,
                                             AppTelemetry telemetry, CorrelationIdOptions correlationOptions)
    {
        try
        {
            var message = InboundMessageMapper.FromSqs(record);
            using (message.BeginCorrelationScope(telemetry.Logger, correlationOptions))
            {
                return await TryHandleAsync(services, message, context, telemetry);
            }
        }
        catch (Exception exception)
        {
            telemetry.LogError(HandleCallSite, exception, "Failed to read SQS message {MessageId}", record.MessageId);
            return false;
        }
    }

    // Catches inside the correlation scope, so the failure logs carry the message's identifiers.
    private async Task<bool> TryHandleAsync(IServiceProvider services, InboundMessage message, ILambdaContext context,
                                            AppTelemetry telemetry)
    {
        try
        {
            telemetry.LogInformation(HandleCallSite, "Processing SQS message {MessageId}", message.Id);
            await HandleMessageAsync(services, message, context);
            return true;
        }
        catch (NonRetryableMessageException exception)
        {
            telemetry.LogError(HandleCallSite, exception,
                "Failed to process SQS message {MessageId}; acknowledging it because it must not be retried", message.Id);
            return true;
        }
        catch (Exception exception)
        {
            telemetry.LogError(HandleCallSite, exception, "Failed to process SQS message {MessageId}", message.Id);
            return false;
        }
    }
}
