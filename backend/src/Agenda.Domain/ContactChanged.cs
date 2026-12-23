namespace Agenda.Domain;

// No personal contact data is copied into the event or audit log.
public sealed record ContactChanged(Guid EventId, Guid ContactId, string OwnerId, string Action, DateTimeOffset OccurredAt);

public sealed class OutboxMessage
{
    public Guid Id { get; set; }
    public string Payload { get; set; } = "";
    public DateTimeOffset OccurredAt { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
}

public sealed class AuditEntry
{
    public Guid EventId { get; set; }
    public Guid ContactId { get; set; }
    public string OwnerId { get; set; } = "";
    public string Action { get; set; } = "";
    public DateTimeOffset OccurredAt { get; set; }
}
