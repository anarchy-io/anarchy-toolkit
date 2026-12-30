using Anarchy.Toolkit.Core.Messaging.Abstractions.Entity.MessageBroker;
using Anarchy.Toolkit.Core.Messaging.Abstractions.Service.MessageBroker;
using Anarchy.Toolkit.Core.Messaging.Abstractions.Service.MessageBroker.Exceptions;
using Anarchy.Toolkit.Core.Telemetry;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Service.MessageBroker.Aws.Publisher;
using Anarchy.Toolkit.Infrastructure.Messaging.Aws.Service.MessageBroker.Aws.Publisher.Exceptions;
using Anarchy.Toolkit.Testing.Telemetry;
using AwesomeAssertions;
using System;

namespace Anarchy.Toolkit.Tests.Unit.Infrastructure.Messaging.Aws.Service.MessageBroker.Aws.Publisher;

public class AwsMessageBrokerPublisherBaseTest
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PublishAsync_ReportsLogsAndMetricsThroughTheInjectedTelemetry(bool fail)
    {
        var token = TestContext.Current.CancellationToken;
        using var telemetry = new TestTelemetry();
        var publisher = new Publisher(telemetry.Telemetry, fail);
        var message = new OutboundMessage("1", "orders", "message", deduplicationId: "1");

        if (fail)
        {
            var action = () => publisher.PublishAsync(message, token);
            await action.Should().ThrowAsync<MessagePublishException>();
        }
        else
        {
            await publisher.PublishAsync(message, token);
        }

        telemetry.Logs.Should().Contain(log => log.Message.Contains(fail ? "Failed to publish" : "Published outbound"));
        telemetry.Metrics.Metrics.Should().Contain(metric => metric.Kind == MetricKind.Counter
                                                            && metric.Name.EndsWith("publish_async.execution_count")
                                                            && metric.HasTag("success", !fail));
    }

    [Fact]
    public async Task PublishAsync_WhenSendThrowsUnrequestedCancellation_WrapsAndCountsFailure()
    {
        using var telemetry = new TestTelemetry();
        var failure = new OperationCanceledException("The caller did not request cancellation.");
        var publisher = new Publisher(telemetry.Telemetry, sendRequest: _ => Task.FromException(failure));
        var message = new OutboundMessage("1", "orders", "message");

        var act = () => publisher.PublishAsync(message, CancellationToken.None);

        (await act.Should().ThrowAsync<MessagePublishException>()).Which.InnerException.Should().BeSameAs(failure);
        telemetry.Logs.Should().Contain(log => log.Message.Contains("Failed to publish", StringComparison.Ordinal));
        telemetry.Metrics.Metrics.Should().Contain(metric => metric.Kind == MetricKind.Counter
            && metric.Name.EndsWith("execution_count", StringComparison.Ordinal)
            && metric.HasTag("success", false));
    }

    [Fact]
    public async Task PublishAsync_WhenSingleSendIsCancelled_WrapsAndCountsFailure()
    {
        using var telemetry = new TestTelemetry();
        using var cancellationSource = new CancellationTokenSource();
        cancellationSource.Cancel();
        var cancellationException = new OperationCanceledException(cancellationSource.Token);
        var publisher = new Publisher(telemetry.Telemetry, sendRequest: cancellationToken => {
            cancellationToken.Should().Be(cancellationSource.Token);
            return Task.FromException(cancellationException);
        });
        var message = new OutboundMessage("1", "orders", "message");

        var act = () => publisher.PublishAsync(message, cancellationSource.Token);

        (await act.Should().ThrowAsync<MessagePublishException>()).Which.InnerException.Should().BeSameAs(cancellationException);
        SumTotalCount(telemetry, success: false).Should().Be(1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PublishWithCancellationAsync_WhenCancelled_PropagatesWithoutFailureMetrics(bool alreadyCancelled)
    {
        using var telemetry = new TestTelemetry();
        using var cancellationSource = new CancellationTokenSource();
        var sent = 0;
        var publisher = new Publisher(telemetry.Telemetry, sendRequest: token => {
            sent++;
            cancellationSource.Cancel();
            return Task.FromCanceled(token);
        });
        if (alreadyCancelled)
        {
            cancellationSource.Cancel();
        }

        var act = () => publisher.PublishWithCancellationAsync(Messages("one")[0], cancellationSource.Token);

        (await act.Should().ThrowAsync<OperationCanceledException>())
            .Which.CancellationToken.Should().Be(cancellationSource.Token);
        sent.Should().Be(alreadyCancelled ? 0 : 1);
        AssertNoFailureMetrics(telemetry);
    }

    [Fact]
    public async Task PublishWithCancellationAsync_WhenCancelledAsTheSendCompletes_SucceedsWithThePublishAsyncMetrics()
    {
        using var telemetry = new TestTelemetry();
        using var cancellationSource = new CancellationTokenSource();
        var publisher = new Publisher(telemetry.Telemetry, sendRequest: _ => {
            cancellationSource.Cancel();
            return Task.CompletedTask;
        });

        await publisher.PublishWithCancellationAsync(Messages("one")[0], cancellationSource.Token);

        telemetry.Metrics.Metrics.Should().ContainSingle(metric => metric.Kind == MetricKind.Counter
            && metric.Name.EndsWith("publish_async.execution_count", StringComparison.Ordinal)
            && metric.HasTag("success", true));
        AssertNoFailureMetrics(telemetry);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PublishWithCancellationAsync_WhenTheSendFailsWithoutRequestedCancellation_WrapsAndCountsFailure(
        bool unrequestedCancellation)
    {
        using var telemetry = new TestTelemetry();
        Exception failure = unrequestedCancellation
            ? new OperationCanceledException("The caller did not request cancellation.")
            : new InvalidOperationException("send failed");
        var publisher = new Publisher(telemetry.Telemetry, sendRequest: _ => Task.FromException(failure));

        var act = () => publisher.PublishWithCancellationAsync(Messages("one")[0], CancellationToken.None);

        (await act.Should().ThrowAsync<MessagePublishException>()).Which.InnerException.Should().BeSameAs(failure);
        SumTotalCount(telemetry, success: false).Should().Be(1);
    }

    [Fact]
    public async Task PublishWithDistinctCallbackErrorsAsync_WhenBatchSendIsCancelled_DoesNotRunLaterCallbacksOrChunks()
    {
        using var telemetry = new TestTelemetry();
        using var cancellationSource = new CancellationTokenSource();
        var cancellationException = new OperationCanceledException(cancellationSource.Token);
        var sent = 0;
        var beforeCallbacks = new List<string>();
        var afterCallbacks = new List<bool>();
        var publisher = new Publisher(telemetry.Telemetry,
            sendBatchRequest: cancellationToken => {
                cancellationToken.Should().Be(cancellationSource.Token);
                sent++;
                cancellationSource.Cancel();
                return Task.FromException(cancellationException);
            },
            batchSize: 1);
        OutboundMessage[] messages = [
            new("one", "orders", "message"),
            new("two", "orders", "message"),
            new("three", "orders", "message")
        ];

        var act = () => publisher.PublishWithDistinctCallbackErrorsAsync(messages,
            (batch, _) => {
                beforeCallbacks.Add(batch.Single().Id);
                return Task.CompletedTask;
            },
            (success, _, _) => {
                afterCallbacks.Add(success);
                return Task.CompletedTask;
            },
            continueOnFailure: true,
            cancellationToken: cancellationSource.Token);

        (await act.Should().ThrowAsync<OperationCanceledException>()).Which.Should().BeSameAs(cancellationException);
        sent.Should().Be(1);
        beforeCallbacks.Should().Equal("one");
        afterCallbacks.Should().BeEmpty();
        AssertNoFailureMetrics(telemetry);
    }

    [Fact]
    public async Task PublishWithDistinctCallbackErrorsAsync_WhenBeforeCallbackCancels_DoesNotSendOrRunLaterCallbacks()
    {
        using var telemetry = new TestTelemetry();
        using var cancellationSource = new CancellationTokenSource();
        var sent = 0;
        var beforeCallbacks = new List<string>();
        var afterCallbacks = new List<bool>();
        var publisher = new Publisher(telemetry.Telemetry,
            sendBatchRequest: _ => {
                sent++;
                return Task.CompletedTask;
            },
            batchSize: 1);
        OutboundMessage[] messages = [
            new("one", "orders", "message"),
            new("two", "orders", "message")
        ];

        var act = () => publisher.PublishWithDistinctCallbackErrorsAsync(messages,
            (batch, _) => {
                beforeCallbacks.Add(batch.Single().Id);
                cancellationSource.Cancel();
                return Task.CompletedTask;
            },
            (success, _, _) => {
                afterCallbacks.Add(success);
                return Task.CompletedTask;
            },
            continueOnFailure: true,
            cancellationToken: cancellationSource.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        sent.Should().Be(0);
        beforeCallbacks.Should().Equal("one");
        afterCallbacks.Should().BeEmpty();
        AssertNoFailureMetrics(telemetry);
    }

    [Fact]
    public async Task PublishWithDistinctCallbackErrorsAsync_WhenCancelledAsTheSendCompletes_ReportsTheChunkAndSendsNoMore()
    {
        using var telemetry = new TestTelemetry();
        using var cancellationSource = new CancellationTokenSource();
        var sent = 0;
        var afterCallbacks = new List<(bool Success, string Id, bool IsCancelled)>();
        var publisher = new Publisher(telemetry.Telemetry,
            sendBatchRequest: _ => {
                sent++;
                cancellationSource.Cancel();
                return Task.CompletedTask;
            },
            batchSize: 1);
        OutboundMessage[] messages = [
            new("one", "orders", "message"),
            new("two", "orders", "message")
        ];

        var act = () => publisher.PublishWithDistinctCallbackErrorsAsync(messages, null,
            (success, batch, token) => {
                afterCallbacks.Add((success, batch.Single().Id, token.IsCancellationRequested));
                return Task.CompletedTask;
            },
            continueOnFailure: true,
            cancellationToken: cancellationSource.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        sent.Should().Be(1);
        afterCallbacks.Should().Equal((true, "one", false));
        AssertPublishedCount(telemetry, 1);
        AssertNoFailureMetrics(telemetry);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Publish_WhenCancelledAsTheLastSendCompletes_Succeeds(bool distinct)
    {
        using var telemetry = new TestTelemetry();
        using var cancellationSource = new CancellationTokenSource();
        var afterCallbacks = new List<(bool Success, bool IsCancelled)>();
        var publisher = new Publisher(telemetry.Telemetry,
            sendBatchRequest: _ => {
                cancellationSource.Cancel();
                return Task.CompletedTask;
            });

        await PublishAsync(publisher, distinct, Messages("one"), null,
            (success, _, token) => {
                afterCallbacks.Add((success, token.IsCancellationRequested));
                return Task.CompletedTask;
            },
            false, cancellationSource.Token);

        afterCallbacks.Should().Equal((true, !distinct));
        AssertPublishedCount(telemetry, 1);
        AssertNoFailureMetrics(telemetry);
    }

    [Fact]
    public async Task PublishAsync_WhenTheAfterCallbackThrowsCancellation_CountsTheSentChunkAsPublished()
    {
        using var telemetry = new TestTelemetry();
        using var cancellationSource = new CancellationTokenSource();
        var afterCallbacks = new List<bool>();
        var publisher = new Publisher(telemetry.Telemetry);

        var act = () => publisher.PublishAsync([new OutboundMessage("one", "orders", "message")], null,
            (success, _, _) => {
                afterCallbacks.Add(success);
                cancellationSource.Cancel();
                return Task.FromCanceled(cancellationSource.Token);
            },
            cancellationToken: cancellationSource.Token);

        var result = await act.Should().ThrowAsync<MessageBatchPublishException>();
        result.Which.FailedMessageCount.Should().Be(0);
        result.Which.InnerException.Should().BeAssignableTo<OperationCanceledException>();
        afterCallbacks.Should().Equal(true);
        AssertPublishedCount(telemetry, 1);
        AssertNoFailureMetrics(telemetry);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PublishWithDistinctCallbackErrorsAsync_WhenCancelledAsTheSendFails_ReportsTheFailureAndSendsNoMore(bool continueOnFailure)
    {
        using var telemetry = new TestTelemetry();
        using var cancellationSource = new CancellationTokenSource();
        var failure = new InvalidOperationException("send failed");
        var sent = 0;
        var afterCallbacks = new List<(bool Success, string Id, bool IsCancelled)>();
        var publisher = new Publisher(telemetry.Telemetry,
            sendBatchRequest: _ => {
                sent++;
                cancellationSource.Cancel();
                return Task.FromException(failure);
            },
            batchSize: 1);
        OutboundMessage[] messages = [
            new("one", "orders", "message"),
            new("two", "orders", "message")
        ];

        var act = () => publisher.PublishWithDistinctCallbackErrorsAsync(messages, null,
            (success, batch, token) => {
                afterCallbacks.Add((success, batch.Single().Id, token.IsCancellationRequested));
                return Task.CompletedTask;
            },
            continueOnFailure,
            cancellationSource.Token);

        if (continueOnFailure)
        {
            await act.Should().ThrowAsync<OperationCanceledException>();
        }
        else
        {
            var result = await act.Should().ThrowAsync<MessageBatchPublishException>();
            result.Which.InnerException.Should().BeSameAs(failure);
            result.Which.FailedMessageCount.Should().Be(1);
        }

        sent.Should().Be(1);
        afterCallbacks.Should().Equal((false, "one", false));
        telemetry.Metrics.Metrics.Should().ContainSingle(metric => metric.Kind == MetricKind.Counter
            && metric.Name.EndsWith(".chunk.execution_count", StringComparison.Ordinal)
            && metric.HasTag("success", false));
        telemetry.Logs.Should().Contain(log => log.Message.Contains("Failed to publish", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Publish_WhenOnlyTheAfterCallbackFails_ReportsEachSentChunkOnce(bool distinct, bool continueOnFailure)
    {
        using var telemetry = new TestTelemetry();
        var failure = new InvalidOperationException("callback failed");
        var afterCallbacks = new List<(bool Success, string Id)>();
        var publisher = new Publisher(telemetry.Telemetry, batchSize: 2);

        var act = () => PublishAsync(publisher, distinct, Messages("one", "two", "three"), null,
            (success, batch, _) => {
                afterCallbacks.Add((success, batch.First().Id));
                return batch.First().Id == "one" ? Task.FromException(failure) : Task.CompletedTask;
            },
            continueOnFailure, TestContext.Current.CancellationToken);

        if (distinct)
        {
            var result = await act.Should().ThrowAsync<MessageBatchCallbackException>();
            result.Which.Should().NotBeAssignableTo<MessageBrokerPublisherException>();
            result.Which.InnerException.Should().BeSameAs(failure);
            result.Which.PublishedMessageCount.Should().Be(continueOnFailure ? 3 : 2);
        }
        else
        {
            var result = await act.Should().ThrowAsync<MessageBatchPublishException>();
            result.Which.InnerException.Should().BeSameAs(failure);
            result.Which.FailedMessageCount.Should().Be(0);
        }

        (bool Success, string Id)[] expectedCallbacks = continueOnFailure ? [(true, "one"), (true, "three")] : [(true, "one")];
        afterCallbacks.Should().Equal(expectedCallbacks);
        SumTotalCount(telemetry, success: true).Should().Be(continueOnFailure ? 3 : 2);
        AssertNoFailureMetrics(telemetry);
        telemetry.Logs.Should().ContainSingle(log => log.Message.Contains("after callback failed", StringComparison.Ordinal));
        telemetry.Metrics.Metrics.Should().NotContain(metric => metric.Kind != MetricKind.Counter
            && !metric.Name.Contains(".chunk.", StringComparison.Ordinal)
            && metric.HasTag("success", true), "the whole call failed");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Publish_WhenEveryAfterCallbackFails_ContinuesAndKeepsEveryFailure(bool distinct)
    {
        using var telemetry = new TestTelemetry();
        var failures = new List<Exception>();
        var publisher = new Publisher(telemetry.Telemetry, batchSize: 1);

        var act = () => PublishAsync(publisher, distinct, Messages("one", "two"), null,
            (success, batch, _) => {
                success.Should().BeTrue();
                failures.Add(new InvalidOperationException(batch.Single().Id));
                throw failures[^1];
            },
            true, TestContext.Current.CancellationToken);

        var exception = (await act.Should().ThrowAsync<Exception>()).Which;
        exception.Should().BeOfType(distinct ? typeof(MessageBatchCallbackException) : typeof(MessageBatchPublishException));
        failures.Should().HaveCount(2);
        exception.InnerException.Should().BeOfType<AggregateException>()
            .Which.InnerExceptions.Should().Equal(failures);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Publish_WhenTheSendAndTheAfterCallbackFail_ReportsBothAsAPublishFailure(bool distinct, bool continueOnFailure)
    {
        using var telemetry = new TestTelemetry();
        var sendFailure = new InvalidOperationException("send failed");
        var callbackFailure = new InvalidOperationException("callback failed");
        var sent = 0;
        var afterCallbacks = new List<bool>();
        var publisher = new Publisher(telemetry.Telemetry,
            sendBatchRequest: _ => ++sent == 1 ? Task.FromException(sendFailure) : Task.CompletedTask,
            batchSize: 2);

        var act = () => PublishAsync(publisher, distinct, Messages("one", "two", "three"), null,
            (success, _, _) => {
                afterCallbacks.Add(success);
                return success ? Task.CompletedTask : Task.FromException(callbackFailure);
            },
            continueOnFailure, TestContext.Current.CancellationToken);

        var result = await act.Should().ThrowAsync<MessageBatchPublishException>();
        result.Which.FailedMessageCount.Should().Be(2);
        result.Which.InnerException.Should().BeOfType<AggregateException>()
            .Which.InnerExceptions.Should().Equal(sendFailure, callbackFailure);
        bool[] expectedCallbacks = continueOnFailure ? [false, true] : [false];
        afterCallbacks.Should().Equal(expectedCallbacks);
        SumTotalCount(telemetry, success: false).Should().Be(2);
        SumTotalCount(telemetry, success: true).Should().Be(continueOnFailure ? 1 : 0);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(true, false)]
    public async Task Publish_WhenDifferentChunksFail_PutsTheSendFailureFirst(bool distinct, bool sendFailsFirst)
    {
        using var telemetry = new TestTelemetry();
        var sendFailure = new InvalidOperationException("send failed");
        var callbackFailure = new InvalidOperationException("callback failed");
        var sent = 0;
        var publisher = new Publisher(telemetry.Telemetry,
            sendBatchRequest: _ => ++sent == (sendFailsFirst ? 1 : 2) ? Task.FromException(sendFailure) : Task.CompletedTask,
            batchSize: 1);

        var act = () => PublishAsync(publisher, distinct, Messages("one", "two"), null,
            (success, _, _) => success ? Task.FromException(callbackFailure) : Task.CompletedTask,
            true, TestContext.Current.CancellationToken);

        var result = await act.Should().ThrowAsync<MessageBatchPublishException>();
        result.Which.FailedMessageCount.Should().Be(1);
        result.Which.InnerException.Should().BeOfType<AggregateException>()
            .Which.InnerExceptions.Should().Equal(sendFailure, callbackFailure);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Publish_WhenTheBeforeCallbackFails_SkipsTheSendAndReportsTheFailureOnce(bool distinct, bool afterFails)
    {
        using var telemetry = new TestTelemetry();
        var beforeFailure = new InvalidOperationException("before failed");
        var afterFailure = new InvalidOperationException("after failed");
        var sent = 0;
        var afterCallbacks = new List<bool>();
        var publisher = new Publisher(telemetry.Telemetry,
            sendBatchRequest: _ => {
                sent++;
                return Task.CompletedTask;
            });

        var act = () => PublishAsync(publisher, distinct, Messages("one"),
            (_, _) => Task.FromException(beforeFailure),
            (success, _, _) => {
                afterCallbacks.Add(success);
                return afterFails ? Task.FromException(afterFailure) : Task.CompletedTask;
            },
            false, TestContext.Current.CancellationToken);

        var inner = (await act.Should().ThrowAsync<MessageBatchPublishException>()).Which.InnerException;
        if (afterFails)
        {
            inner.Should().BeOfType<AggregateException>().Which.InnerExceptions.Should().Equal(beforeFailure, afterFailure);
        }
        else
        {
            inner.Should().BeSameAs(beforeFailure);
        }

        sent.Should().Be(0);
        afterCallbacks.Should().Equal(false);
    }

    [Fact]
    public async Task PublishAsync_WhenTheBeforeCallbackThrowsARejection_CountsTheWholeUnsentChunkAsFailed()
    {
        using var telemetry = new TestTelemetry();
        var rejection = new MessageBatchEntriesRejectedException([new RejectedBatchEntry(0, "InternalError", null)]);
        var publisher = new Publisher(telemetry.Telemetry);

        var act = () => publisher.PublishAsync(Messages("one", "two"), (_, _) => Task.FromException(rejection), null,
            cancellationToken: TestContext.Current.CancellationToken);

        (await act.Should().ThrowAsync<MessageBatchPublishException>()).Which.FailedMessageCount.Should().Be(2);
        SumTotalCount(telemetry, success: true).Should().Be(0);
        SumTotalCount(telemetry, success: false).Should().Be(2);
    }

    [Theory]
    [InlineData(false, false, 2)]
    [InlineData(false, true, 1)]
    [InlineData(false, true, 2)]
    [InlineData(true, false, 2)]
    [InlineData(true, true, 1)]
    [InlineData(true, true, 2)]
    public async Task Publish_WhenTheAfterCallbackThrowsCancellationForAFailedSend_KeepsTheSendFailure(
        bool distinct, bool continueOnFailure, int messageCount)
    {
        using var telemetry = new TestTelemetry();
        using var cancellationSource = new CancellationTokenSource();
        var sendFailure = new InvalidOperationException("send failed");
        var sent = 0;
        var afterCallbacks = new List<bool>();
        var publisher = new Publisher(telemetry.Telemetry,
            sendBatchRequest: _ => {
                sent++;
                return Task.FromException(sendFailure);
            },
            batchSize: 1);

        var act = () => PublishAsync(publisher, distinct, Messages("one", "two").Take(messageCount).ToArray(), null,
            (success, _, _) => {
                afterCallbacks.Add(success);
                cancellationSource.Cancel();
                return Task.FromCanceled(cancellationSource.Token);
            },
            continueOnFailure, cancellationSource.Token);

        var attempts = !distinct && continueOnFailure ? messageCount : 1;

        if (distinct && continueOnFailure && messageCount > 1)
        {
            await act.Should().ThrowAsync<OperationCanceledException>("the next chunk observes the cancellation");
        }
        else
        {
            var exception = (await act.Should().ThrowAsync<MessageBatchPublishException>()).Which;
            exception.FailedMessageCount.Should().Be(attempts);
            var failures = exception.InnerException.Should().BeOfType<AggregateException>().Which.InnerExceptions;
            failures.Should().HaveCount(attempts * 2);
            failures.Take(attempts).Should().OnlyContain(failure => ReferenceEquals(failure, sendFailure));
            failures.Skip(attempts).Should().AllBeAssignableTo<OperationCanceledException>();
        }

        sent.Should().Be(attempts);
        afterCallbacks.Should().Equal(Enumerable.Repeat(false, attempts));
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 1)]
    [InlineData(true, 2)]
    public async Task PublishWithDistinctCallbackErrorsAsync_WhenCancelledAndTheAfterCallbackFails_OnlyALaterChunkCancels(
        bool continueOnFailure, int messageCount)
    {
        using var telemetry = new TestTelemetry();
        using var cancellationSource = new CancellationTokenSource();
        var callbackFailure = new InvalidOperationException("callback failed");
        var publisher = new Publisher(telemetry.Telemetry, batchSize: 1);

        var act = () => publisher.PublishWithDistinctCallbackErrorsAsync(
            Messages("one", "two").Take(messageCount).ToArray(), null,
            (_, _, token) => {
                cancellationSource.Cancel();
                token.IsCancellationRequested.Should().BeFalse();
                return Task.FromException(callbackFailure);
            },
            continueOnFailure, cancellationSource.Token);

        if (continueOnFailure && messageCount > 1)
        {
            await act.Should().ThrowAsync<OperationCanceledException>();
        }
        else
        {
            (await act.Should().ThrowAsync<MessageBatchCallbackException>())
                .Which.InnerException.Should().BeSameAs(callbackFailure);
        }

        AssertPublishedCount(telemetry, 1);
        AssertNoFailureMetrics(telemetry);
    }

    [Fact]
    public async Task PublishWithDistinctCallbackErrorsAsync_WhenTheAfterCallbackThrowsRequestedCancellation_PropagatesIt()
    {
        using var telemetry = new TestTelemetry();
        using var cancellationSource = new CancellationTokenSource();
        var cancellation = new OperationCanceledException(cancellationSource.Token);
        var publisher = new Publisher(telemetry.Telemetry);

        var act = () => publisher.PublishWithDistinctCallbackErrorsAsync(Messages("one"), null,
            (_, _, _) => {
                cancellationSource.Cancel();
                return Task.FromException(cancellation);
            },
            cancellationToken: cancellationSource.Token);

        (await act.Should().ThrowAsync<OperationCanceledException>()).Which.Should().BeSameAs(cancellation);
        AssertPublishedCount(telemetry, 1);
        AssertNoFailureMetrics(telemetry);
    }

    [Fact]
    public async Task PublishWithDistinctCallbackErrorsAsync_WhenTheAfterCallbackThrowsUnrequestedCancellation_ReportsACallbackFailure()
    {
        using var telemetry = new TestTelemetry();
        var failure = new OperationCanceledException("The caller did not request cancellation.");
        var publisher = new Publisher(telemetry.Telemetry);

        var act = () => publisher.PublishWithDistinctCallbackErrorsAsync(Messages("one"), null,
            (_, _, _) => Task.FromException(failure), cancellationToken: CancellationToken.None);

        (await act.Should().ThrowAsync<MessageBatchCallbackException>()).Which.InnerException.Should().BeSameAs(failure);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task PublishAsync_WhenCancelledDuringABatch_WrapsItAndNotifiesEachAttemptedChunk(
        bool cancelInBeforeCallback, bool continueOnFailure)
    {
        using var telemetry = new TestTelemetry();
        using var cancellationSource = new CancellationTokenSource();
        var failures = new List<Exception>();
        var afterCallbacks = new List<(bool Success, string Id, CancellationToken Token)>();
        var publisher = new Publisher(telemetry.Telemetry,
            sendBatchRequest: token => {
                cancellationSource.Cancel();
                failures.Add(new OperationCanceledException(token));
                return Task.FromException(failures[^1]);
            },
            batchSize: 1);

        var act = () => publisher.PublishAsync(Messages("one", "two"),
            (_, _) => {
                if (cancelInBeforeCallback)
                {
                    cancellationSource.Cancel();
                }

                return Task.CompletedTask;
            },
            (success, batch, token) => {
                afterCallbacks.Add((success, batch.Single().Id, token));
                return Task.CompletedTask;
            },
            continueOnFailure, cancellationSource.Token);

        var expectedIds = continueOnFailure ? new[] { "one", "two" } : ["one"];
        var result = await act.Should().ThrowAsync<MessageBatchPublishException>();
        result.Which.FailedMessageCount.Should().Be(expectedIds.Length);
        failures.Should().HaveCount(expectedIds.Length);
        result.Which.InnerException.Should().BeSameAs(failures[^1]);
        afterCallbacks.Should().Equal(expectedIds.Select(id => (false, id, cancellationSource.Token)));
        SumTotalCount(telemetry, success: false).Should().Be(expectedIds.Length);
    }

    [Fact]
    public async Task PublishAsync_WhenABatchWithoutCallbacksIsCancelled_WrapsIt()
    {
        using var telemetry = new TestTelemetry();
        using var cancellationSource = new CancellationTokenSource();
        cancellationSource.Cancel();
        var cancellation = new OperationCanceledException(cancellationSource.Token);
        var publisher = new Publisher(telemetry.Telemetry, sendBatchRequest: _ => Task.FromException(cancellation));

        var act = () => publisher.PublishAsync(Messages("one"), cancellationToken: cancellationSource.Token);

        var result = await act.Should().ThrowAsync<MessageBatchPublishException>();
        result.Which.FailedMessageCount.Should().Be(1);
        result.Which.InnerException.Should().BeSameAs(cancellation);
    }

    private static OutboundMessage[] Messages(params string[] ids) =>
        ids.Select(id => new OutboundMessage(id, "orders", "message")).ToArray();

    private static Task PublishAsync(
        Publisher publisher,
        bool distinct,
        OutboundMessage[] messages,
        IMessageBrokerPublisher.PublishBatchCallbackBeforeAsync? before,
        IMessageBrokerPublisher.PublishBatchCallbackAfterAsync? after,
        bool continueOnFailure,
        CancellationToken cancellationToken) =>
        distinct
            ? publisher.PublishWithDistinctCallbackErrorsAsync(messages, before, after, continueOnFailure, cancellationToken)
            : publisher.PublishAsync(messages, before, after, continueOnFailure, cancellationToken);

    private static double SumTotalCount(TestTelemetry telemetry, bool success) =>
        telemetry.Metrics.Metrics.Where(metric => metric.Kind == MetricKind.Counter
            && metric.Name.EndsWith("execution_count", StringComparison.Ordinal)
            && !metric.Name.Contains(".chunk.", StringComparison.Ordinal)
            && metric.HasTag("success", success)).Sum(metric => metric.Value);

    private static void AssertPublishedCount(TestTelemetry telemetry, int expected)
    {
        var counters = telemetry.Metrics.Metrics.Where(metric => metric.Kind == MetricKind.Counter
            && metric.Name.EndsWith("execution_count", StringComparison.Ordinal)
            && metric.HasTag("success", true)).ToList();
        counters.Should().HaveCount(2, "the chunk and the whole call are counted");
        counters.Should().OnlyContain(metric => metric.Value == expected);
    }

    private static void AssertNoFailureMetrics(TestTelemetry telemetry)
    {
        telemetry.Metrics.Metrics.Should().NotContain(metric => metric.Kind == MetricKind.Counter
            && metric.Name.EndsWith("execution_count", StringComparison.Ordinal)
            && metric.HasTag("success", false));
        telemetry.Logs.Should().NotContain(log => log.Message.Contains("Failed to publish", StringComparison.Ordinal));
    }

    private sealed class Publisher(
        AppTelemetry telemetry,
        bool fail = false,
        Func<CancellationToken, Task>? sendRequest = null,
        Func<CancellationToken, Task>? sendBatchRequest = null,
        int batchSize = 10)
        : AwsMessageBrokerPublisherBase<string, string[]>(new Builder(), telemetry, null, batchSize)
    {
        protected override Task SendRequestAsync(string request, CancellationToken cancellationToken) =>
            sendRequest?.Invoke(cancellationToken)
            ?? (fail ? Task.FromException(new InvalidOperationException("failed")) : Task.CompletedTask);

        protected override Task SendBatchRequestAsync(string[] request, CancellationToken cancellationToken) =>
            sendBatchRequest?.Invoke(cancellationToken) ?? Task.CompletedTask;
    }

    private sealed class Builder : IAwsPublisherRequestBuilder<string, string[]>
    {
        public string FromOutboundMessage(OutboundMessage message) => message.Message;
        public string[] FromOutboundMessage(OutboundMessage[] messages) => messages.Select(message => message.Message).ToArray();
    }
}
