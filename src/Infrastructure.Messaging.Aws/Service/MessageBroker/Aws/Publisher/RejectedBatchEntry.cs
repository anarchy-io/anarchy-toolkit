namespace Anarchy.Toolkit.Infrastructure.Messaging.Aws.Service.MessageBroker.Aws.Publisher;

/// <summary>An entry of a batch request that AWS rejected although the request itself succeeded.</summary>
/// <param name="Index">
/// The zero-based position of the message in the batch request (the chunk, not the whole publish call), or -1 when AWS
/// returned an entry id that was not in the request.
/// </param>
/// <param name="Code">The AWS error code.</param>
/// <param name="Message">The AWS explanation of the failure, if any.</param>
public sealed record RejectedBatchEntry(int Index, string? Code, string? Message);
