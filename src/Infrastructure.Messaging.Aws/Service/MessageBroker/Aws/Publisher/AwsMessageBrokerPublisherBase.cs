using Anarchy.Toolkit.Core.Extensions.System;
using Anarchy.Toolkit.Core.Messaging.Abstractions.Entity.MessageBroker;
using Anarchy.Toolkit.Core.Messaging.Abstractions.Service.MessageBroker;
using Anarchy.Toolkit.Core.Messaging.Abstractions.Service.MessageBroker.Exceptions;
using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Core.Telemetry.Extensions.System;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Entity.Configuration.Amazon;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Service.MessageBroker.Aws.Publisher.Exceptions;
using Microsoft.Extensions.Logging;
using System.Diagnostics;

namespace Anarchy.Toolkit.Infrastructure.Messaging.Aws.Service.MessageBroker.Aws.Publisher;

/// <summary>
/// AWS-specific <see cref="IMessageBrokerPublisher"/>, parameterised by the SDK request type so SNS and SQS
/// publishers can be resolved independently from the container.
/// </summary>
/// <typeparam name="TRequest">The AWS single-message request type that identifies the transport.</typeparam>
public interface IAwsMessageBrokerPublisher<TRequest> : IMessageBrokerPublisher;

/// <summary>
/// Base class for AWS message-broker publishers. Builds SDK requests via an
/// <see cref="IAwsPublisherRequestBuilder{TRequest, TBatchRequest}"/>, sends them through the transport-specific
/// <see cref="SendRequestAsync"/>/<see cref="SendBatchRequestAsync"/>, and records logs and metrics through the
/// <see cref="AppTelemetry"/>.
/// </summary>
/// <remarks>
/// <para>
/// Every registered <see cref="IOutboundMessageEnricher"/> runs on each message, in registration order, before the
/// request is built, so enriched attributes count towards the size limit and the compression decision.
/// </para>
/// <para>
/// Batch publishing splits the messages into chunks of <c>batchSize</c> (10 by default, the AWS batch limit) and sends them sequentially. The
/// optional "before" callback runs before each chunk is sent, and the "after" callback runs after each chunk with a
/// success flag. Duration and count metrics are recorded per chunk (suffix <c>.chunk</c>) and for the whole call.
/// </para>
/// <para>
/// When <c>continueOnFailure</c> is <see langword="false"/>, the first failing chunk stops publishing; otherwise the
/// remaining chunks are still sent and a single exception is raised at the end. A warning is logged when
/// <c>continueOnFailure</c> is used with FIFO destinations, since ordering may be broken.
/// </para>
/// <para>
/// The <c>PublishAsync</c> overloads treat cancellation like any other failure: a cancelled send is wrapped, counted as
/// failed and reported to the "after" callback, and <c>continueOnFailure</c> still attempts the remaining chunks with the
/// cancelled token. <see cref="PublishWithCancellationAsync"/> and <see cref="PublishWithDistinctCallbackErrorsAsync"/>
/// propagate the caller's cancellation instead.
/// </para>
/// <para>
/// <see cref="PublishWithDistinctCallbackErrorsAsync"/> observes cancellation before each chunk and while it is being
/// sent: an <see cref="OperationCanceledException"/> propagates, later chunks are not sent, and the "after" callback does
/// not run for a chunk whose send was cancelled or never started.
/// </para>
/// <para>
/// With every batch method, a send that completed or failed is always reported: its "after" callback receives an
/// uncancelled token, even if cancellation was requested meanwhile. The <c>PublishAsync</c> completion callback receives
/// the caller's token. A send cancelled in flight may still have reached AWS.
/// </para>
/// <para>
/// The "after" callback runs at most once per chunk and its failure never changes the reported send outcome. It is
/// logged and follows <c>continueOnFailure</c> like a failed chunk. When only callbacks failed, <c>PublishAsync</c>
/// throws a <see cref="MessageBatchPublishException"/> whose <see cref="MessageBatchPublishException.FailedMessageCount"/>
/// is 0, while <see cref="PublishWithDistinctCallbackErrorsAsync"/> throws a <see cref="MessageBatchCallbackException"/>.
/// In both cases every attempted chunk was sent: retrying the whole call would publish those messages again. When sends
/// failed too, both throw a <see cref="MessageBatchPublishException"/> whose inner <see cref="AggregateException"/> lists
/// the send failures before the callback failures.
/// </para>
/// <para>
/// AWS can answer a batch request successfully and still reject some of its entries. Such a chunk fails with a
/// <see cref="MessageBatchEntriesRejectedException"/>, which becomes the inner exception like any other send failure. Only
/// the rejected entries count as failed; the rest of the chunk counts as published. The "after" callback still receives
/// <see langword="false"/> for the whole chunk, so publishing it again redelivers the accepted messages: consumers must
/// tolerate duplicates.
/// </para>
/// </remarks>
/// <typeparam name="TRequest">The AWS single-message request type.</typeparam>
/// <typeparam name="TBatchRequest">The AWS batch request type.</typeparam>
/// <param name="builderPublisherRequest">Builds AWS requests from outbound messages.</param>
/// <param name="telemetry">The application telemetry used for logging and metrics.</param>
/// <param name="enrichers">The outbound message enrichers to run; <see langword="null"/> for none.</param>
/// <param name="batchSize">Messages per batch request, between 1 and 10. Defaults to 10.</param>
/// <exception cref="ArgumentOutOfRangeException"><paramref name="batchSize"/> is outside 1 to 10.</exception>
public abstract class AwsMessageBrokerPublisherBase<TRequest, TBatchRequest>(
    IAwsPublisherRequestBuilder<TRequest, TBatchRequest> builderPublisherRequest,
    AppTelemetry telemetry,
    IEnumerable<IOutboundMessageEnricher>? enrichers,
    int batchSize = AwsMessagingOptions.AwsMaxBatchSize) : IAwsMessageBrokerPublisher<TRequest>
{
    /// <summary>Creates a publisher without enrichers and with the AWS batch limit of 10.</summary>
    /// <param name="builderPublisherRequest">Builds AWS requests from outbound messages.</param>
    /// <param name="telemetry">The application telemetry used for logging and metrics.</param>
    public AwsMessageBrokerPublisherBase(IAwsPublisherRequestBuilder<TRequest, TBatchRequest> builderPublisherRequest,
                                         AppTelemetry telemetry)
        : this(builderPublisherRequest, telemetry, null)
    {
    }

    private readonly IOutboundMessageEnricher[] _enrichers = enrichers?.ToArray() ?? [];

    private readonly int _batchSize = batchSize is >= 1 and <= AwsMessagingOptions.AwsMaxBatchSize
        ? batchSize
        : throw new ArgumentOutOfRangeException(nameof(batchSize), batchSize,
            $"The batch size must be between 1 and {AwsMessagingOptions.AwsMaxBatchSize}.");

    /// <inheritdoc/>
    /// <exception cref="MessagePublishException">Building or sending the request failed or was cancelled; wraps the original exception.</exception>
    public Task PublishAsync(OutboundMessage outboundMessage,
                             CancellationToken? cancellationToken = null) =>
        PublishSingleInternalAsync(outboundMessage, cancellationToken ?? CancellationToken.None, propagateCancellation: false);

    /// <summary>
    /// Publishes a message like the single-message <c>PublishAsync</c>, with the same metrics, but lets cancellation
    /// requested by the caller propagate instead of wrapping it and counting it as a failure.
    /// </summary>
    /// <param name="outboundMessage">The message to publish.</param>
    /// <param name="cancellationToken">Token to cancel publishing; nothing is sent if it is already cancelled.</param>
    /// <returns>A task that completes when AWS has accepted the message.</returns>
    /// <exception cref="MessagePublishException">
    /// Building or sending the request failed, including through a cancellation the caller did not request; wraps the
    /// original exception.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// <paramref name="cancellationToken"/> was cancelled before or during the send; a send cancelled in flight may still
    /// have reached AWS.
    /// </exception>
    public Task PublishWithCancellationAsync(OutboundMessage outboundMessage, CancellationToken cancellationToken) =>
        PublishSingleInternalAsync(outboundMessage, cancellationToken, propagateCancellation: true);

    private async Task PublishSingleInternalAsync(
        OutboundMessage outboundMessage,
        CancellationToken cancellationToken,
        bool propagateCancellation)
    {
        // Both public methods record the same metric series
        var caller = this.CalledFrom(nameof(PublishAsync));
        var propagatedToken = propagateCancellation ? cancellationToken : CancellationToken.None;
        var requestType = typeof(TRequest).Name.ToSnakeCase();
        var timer = Stopwatch.StartNew();

        try
        {
            propagatedToken.ThrowIfCancellationRequested();

            await SendRequestAsync(
                builderPublisherRequest.FromOutboundMessage(OutboundMessageEnrichment.Apply(_enrichers, outboundMessage)),
                cancellationToken);

            telemetry.Log(LogLevel.Information, caller, null,
                "Published outbound message for request_type {RequestType} with message_count {MessageCount}",
                requestType,
                1);

            RecordMetrics(caller.ToMetricPrefix(), timer.Elapsed, 1, true);
        }
        catch (OperationCanceledException) when (propagatedToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            RecordMetrics(caller.ToMetricPrefix(), timer.Elapsed, 1, false);
            telemetry.Log(LogLevel.Error, caller, ex,
                "Failed to publish outbound message for request_type {RequestType} with message_count {MessageCount}",
                requestType,
                1);

            throw new MessagePublishException(ex);
        }
    }

    /// <inheritdoc/>
    /// <exception cref="MessageBatchPublishException">One or more chunks failed to publish or were cancelled.</exception>
    public async Task PublishAsync(
        IReadOnlyCollection<OutboundMessage> outboundMessages,
        bool continueOnFailure = false,
        CancellationToken? cancellationToken = null)
    {
        await PublishBatchInternalAsync(
            outboundMessages,
            continueOnFailure,
            null,
            null,
            cancellationToken);
    }

    /// <inheritdoc/>
    /// <exception cref="MessageBatchPublishException">
    /// One or more chunks failed to publish or were cancelled, or only the "after" callback failed, in which case
    /// <see cref="MessageBatchPublishException.FailedMessageCount"/> is 0.
    /// </exception>
    public async Task PublishAsync(
        IReadOnlyCollection<OutboundMessage> outboundMessages,
        IMessageBrokerPublisher.PublishBatchCallbackBeforeAsync? chunkCallbackBeforeAsync,
        IMessageBrokerPublisher.PublishBatchCallbackAfterAsync? chunkCallbackAfterAsync,
        bool continueOnFailure = false,
        CancellationToken? cancellationToken = null)
    {
        await PublishBatchInternalAsync(outboundMessages, continueOnFailure, chunkCallbackBeforeAsync,
            chunkCallbackAfterAsync, cancellationToken);
    }

    /// <summary>
    /// Publishes messages in chunks like the <c>PublishAsync</c> overload with callbacks, but reports a failure of the
    /// "after" callback alone with its own exception type, so it cannot be mistaken for a failed publish, and stops and
    /// propagates when the caller cancels.
    /// </summary>
    /// <param name="outboundMessages">The messages to publish.</param>
    /// <param name="chunkCallbackBeforeAsync">Runs before each chunk is sent; throwing fails the chunk without sending it.</param>
    /// <param name="chunkCallbackAfterAsync">Runs once after each chunk with a success flag.</param>
    /// <param name="continueOnFailure">
    /// Whether to send the remaining chunks after a send or callback failure and throw at the end. Defaults to
    /// <see langword="false"/>: the first failure stops publishing.
    /// </param>
    /// <param name="cancellationToken">Token to cancel publishing; the "after" callback receives an uncancelled token.</param>
    /// <returns>A task that completes when every chunk was sent and every callback succeeded.</returns>
    /// <exception cref="MessageBatchCallbackException">
    /// The "after" callback failed and no chunk failed to publish. With <paramref name="continueOnFailure"/> set to
    /// <see langword="false"/>, later chunks were not sent.
    /// </exception>
    /// <exception cref="MessageBatchPublishException">One or more chunks failed to publish, whether or not callbacks failed too.</exception>
    /// <exception cref="OperationCanceledException">
    /// <paramref name="cancellationToken"/> was cancelled before every chunk was sent, or the "after" callback of a sent
    /// chunk threw it after cancellation was requested; earlier chunks may have been published.
    /// </exception>
    public async Task PublishWithDistinctCallbackErrorsAsync(
        IReadOnlyCollection<OutboundMessage> outboundMessages,
        IMessageBrokerPublisher.PublishBatchCallbackBeforeAsync? chunkCallbackBeforeAsync,
        IMessageBrokerPublisher.PublishBatchCallbackAfterAsync? chunkCallbackAfterAsync,
        bool continueOnFailure = false,
        CancellationToken? cancellationToken = null)
    {
        await PublishBatchInternalAsync(outboundMessages, continueOnFailure, chunkCallbackBeforeAsync,
            chunkCallbackAfterAsync, cancellationToken, distinctCallbackErrors: true);
    }

    private async Task PublishBatchInternalAsync(
        IReadOnlyCollection<OutboundMessage> outboundMessages,
        bool continueOnFailure,
        IMessageBrokerPublisher.PublishBatchCallbackBeforeAsync? chunkCallbackBeforeAsync = null,
        IMessageBrokerPublisher.PublishBatchCallbackAfterAsync? chunkCallbackAfterAsync = null,
        CancellationToken? cancellationToken = null,
        bool distinctCallbackErrors = false)
    {
        var caller = this.CalledFrom();
        var requestType = typeof(TRequest).Name;
        var timer = Stopwatch.StartNew();
        var publishFailures = new List<Exception>();
        var callbackFailures = new List<Exception>();
        var totalPublished = 0;
        var totalFailed = 0;
        var succeeded = false;
        var callerToken = cancellationToken ?? CancellationToken.None;

        // PublishAsync keeps its published contract: cancellation is a wrapped failure
        var propagatedToken = distinctCallbackErrors ? callerToken : CancellationToken.None;
        var completionToken = distinctCallbackErrors ? CancellationToken.None : callerToken;

        if (continueOnFailure && outboundMessages.Any(m => m.Destination.IsFifo()))
        {
            telemetry.Log(LogLevel.Warning, caller, null,
                "continueOnFailure is enabled but messages contain FIFO destinations. This may lead to out-of-order processing.");
        }

        try
        {
            // Split messages into chunks of max batch size
            var batches = outboundMessages
                .Chunk(_batchSize)
                .ToList();

            foreach (var batch in batches)
            {
                var chunkTimer = Stopwatch.StartNew();
                Exception? publishFailure = null;
                var failedCount = 0;
                var sending = false;

                try
                {
                    propagatedToken.ThrowIfCancellationRequested();

                    var batchRequest = builderPublisherRequest.FromOutboundMessage(
                        batch.Select(message => OutboundMessageEnrichment.Apply(_enrichers, message)).ToArray());

                    if (chunkCallbackBeforeAsync != null)
                    {
                        propagatedToken.ThrowIfCancellationRequested();
                        await chunkCallbackBeforeAsync(batch, callerToken);
                        propagatedToken.ThrowIfCancellationRequested();
                    }

                    sending = true;
                    await SendBatchRequestAsync(batchRequest, callerToken);
                }
                catch (OperationCanceledException) when (propagatedToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    publishFailure = ex;
                    failedCount = sending && ex is MessageBatchEntriesRejectedException rejection
                        ? rejection.FailedMessageCount
                        : batch.Length;
                }

                totalPublished += batch.Length - failedCount;
                totalFailed += failedCount;

                if (publishFailure is null)
                {
                    RecordChunkSuccess(caller, chunkTimer, requestType, batch);
                }
                else
                {
                    publishFailures.Add(publishFailure);
                    RecordChunkFailure(caller, chunkTimer, requestType, batch.Length - failedCount, failedCount, publishFailure);
                }

                if (chunkCallbackAfterAsync != null)
                {
                    try
                    {
                        await chunkCallbackAfterAsync(publishFailure is null, batch, completionToken);
                    }
                    catch (OperationCanceledException) when (publishFailure is null
                                                             && propagatedToken.IsCancellationRequested)
                    {
                        // e.g. from a captured token; after a failed send it must not hide the send failure
                        throw;
                    }
                    catch (Exception ex)
                    {
                        callbackFailures.Add(ex);
                        telemetry.Log(LogLevel.Error, caller, ex,
                            "The after callback failed for request_type {RequestType} with message_count {MessageCount} and chunk_published {ChunkPublished}",
                            requestType,
                            batch.Length,
                            publishFailure is null);
                    }
                }

                if (!continueOnFailure && (publishFailures.Count > 0 || callbackFailures.Count > 0))
                {
                    break;
                }
            }

            ThrowIfAnyFailed(publishFailures, callbackFailures, totalPublished, totalFailed, distinctCallbackErrors);
            succeeded = true;
        }
        finally
        {
            RecordFinalMetrics(caller, timer, succeeded, totalPublished, totalFailed);
        }
    }

    private static void ThrowIfAnyFailed(
        List<Exception> publishFailures,
        List<Exception> callbackFailures,
        int totalPublished,
        int totalFailed,
        bool distinctCallbackErrors)
    {
        if (publishFailures.Count > 0)
        {
            throw new MessageBatchPublishException(totalFailed, callbackFailures.Count == 0
                ? publishFailures[^1]
                : new AggregateException([.. publishFailures, .. callbackFailures]));
        }

        if (callbackFailures.Count == 0)
        {
            return;
        }

        var callbackFailure = callbackFailures.Count == 1 ? callbackFailures[0] : new AggregateException(callbackFailures);

        if (distinctCallbackErrors)
        {
            throw new MessageBatchCallbackException(totalPublished, callbackFailure);
        }

        throw new MessageBatchPublishException(0, callbackFailure);
    }

    private void RecordChunkSuccess(CallSite caller, Stopwatch chunkTimer, string requestType, OutboundMessage[] batch)
    {
        telemetry.Log(LogLevel.Information, caller, null,
            "Published outbound message batch for request_type {RequestType} with message_count {MessageCount}",
            requestType,
            batch.Length);

        RecordMetrics($"{caller.ToMetricPrefix()}.chunk", chunkTimer.Elapsed, batch.Length, true);
    }

    private void RecordChunkFailure(
        CallSite caller,
        Stopwatch chunkTimer,
        string requestType,
        int publishedCount,
        int failedCount,
        Exception ex)
    {
        var prefix = $"{caller.ToMetricPrefix()}.chunk";
        RecordMetrics(prefix, chunkTimer.Elapsed, failedCount, false);

        if (publishedCount > 0)
        {
            telemetry.IncrementCounter($"{prefix}.execution_count", publishedCount,
                new KeyValuePair<string, object?>("success", true));
        }

        telemetry.Log(LogLevel.Error, caller, ex,
            "Failed to publish outbound message batch for request_type {RequestType} with message_count {MessageCount}",
            requestType,
            failedCount);
    }

    private void RecordFinalMetrics(
        CallSite caller,
        Stopwatch timer,
        bool succeeded,
        int totalPublished,
        int totalFailed)
    {
        telemetry.RecordDuration(caller, timer.Elapsed,
            new KeyValuePair<string, object?>("success", succeeded));

        if (totalPublished > 0)
        {
            telemetry.IncrementCounter(caller, MetricSuffixes.ExecutionCount, totalPublished,
                new KeyValuePair<string, object?>("success", true));
        }

        if (totalFailed > 0)
        {
            telemetry.IncrementCounter(caller, MetricSuffixes.ExecutionCount, totalFailed,
                new KeyValuePair<string, object?>("success", false));
        }
    }

    private void RecordMetrics(string prefix, TimeSpan duration, int count, bool success)
    {
        KeyValuePair<string, object?>[] tags = [new("success", success)];
        telemetry.RecordDuration($"{prefix}.execution_time", duration, tags);
        telemetry.IncrementCounter($"{prefix}.execution_count", count, tags);
    }

    /// <summary>
    /// Sends a single-message request through the AWS SDK client.
    /// </summary>
    /// <param name="request">The request built from the outbound message.</param>
    /// <param name="cancellationToken">Token to cancel the call.</param>
    /// <returns>A task that completes when AWS has accepted the request.</returns>
    protected abstract Task SendRequestAsync(TRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Sends a batch request (up to 10 entries) through the AWS SDK client.
    /// </summary>
    /// <param name="batchRequest">The batch request built from a chunk of outbound messages.</param>
    /// <param name="cancellationToken">Token to cancel the call.</param>
    /// <returns>A task that completes when AWS has accepted every entry of the batch request.</returns>
    /// <exception cref="MessageBatchEntriesRejectedException">
    /// AWS rejected one or more entries. Implementations throw it so only those entries count as failed.
    /// </exception>
    protected abstract Task SendBatchRequestAsync(TBatchRequest batchRequest, CancellationToken cancellationToken);
}
