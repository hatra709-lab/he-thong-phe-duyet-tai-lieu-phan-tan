namespace Document.Contracts.Events;
public sealed record DocumentApprovedEvent(
    Guid EventId,
    int DocumentId,
    string Title,
    int CreatedById,
    int ApproverId,
    DateTime OccurredAtUtc
);
