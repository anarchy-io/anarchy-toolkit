using Anarchy.Toolkit.Core.Messaging.Abstractions.Service.MessageBroker.Exceptions;

namespace Anarchy.Toolkit.Infrastructure.Messaging.Aws.Service.MessageBroker.Aws.Publisher.Exceptions;

/// <summary>
/// Thrown when AWS accepts a batch request but rejects one or more of its entries.
/// </summary>
/// <remarks>
/// The entries that are not listed were accepted: sending the whole batch again delivers them twice.
/// </remarks>
/// <param name="rejectedEntries">The entries AWS rejected.</param>
/// <param name="destination">The queue URL or topic ARN the batch was sent to.</param>
public class MessageBatchEntriesRejectedException(IReadOnlyList<RejectedBatchEntry> rejectedEntries, string? destination = null)
    : MessageBatchPublishException(rejectedEntries.Count, destination: destination)
{
    /// <summary>
    /// Gets the entries AWS rejected.
    /// </summary>
    public IReadOnlyList<RejectedBatchEntry> RejectedEntries { get; } = rejectedEntries;

    /// <inheritdoc/>
    public override string Message =>
        $"{base.Message}: {string.Join("; ", RejectedEntries.Select(entry => $"[{entry.Index}] {entry.Code}: {entry.Message}"))}";
}
