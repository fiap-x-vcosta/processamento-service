namespace Domain.Entities;

public sealed class InboxMessage
{
    public Guid EventId { get; private set; }

    public DateTimeOffset ProcessedAt { get; private set; }

    private InboxMessage()
    {
    }

    public static InboxMessage Create(Guid eventId, DateTimeOffset processedAt) =>
        new()
        {
            EventId = eventId,
            ProcessedAt = processedAt
        };
}
