namespace Document.Contracts.Events;
public sealed record DocumentRejectedEvent(
    Guid EventId,
    int DocumentId,
    string Title,
    int CreatedById,
    int ApproverId,
    string Reason,
    DateTime OccurredAtUtc
);
