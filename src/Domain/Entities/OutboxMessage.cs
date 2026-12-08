namespace Domain.Entities;

public sealed class OutboxMessage
{
    public Guid Id { get; private set; }

    public Guid EventId { get; private set; }

    public string Type { get; private set; } = string.Empty;

    public int Version { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }

    public string Payload { get; private set; } = string.Empty;

    public DateTimeOffset? PublishedAt { get; private set; }

    private OutboxMessage()
    {
    }

    public static OutboxMessage Create(
        Guid eventId,
        string type,
        int version,
        DateTimeOffset occurredAt,
        string payload)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(type);
        ArgumentException.ThrowIfNullOrWhiteSpace(payload);
        ArgumentOutOfRangeException.ThrowIfLessThan(version, 1);

        return new OutboxMessage
        {
            Id = Guid.NewGuid(),
            EventId = eventId,
            Type = type,
            Version = version,
            OccurredAt = occurredAt,
            Payload = payload
        };
    }

    public void MarkPublished(DateTimeOffset publishedAt)
    {
        if (PublishedAt is not null)
        {
            return;
        }

        PublishedAt = publishedAt;
    }
}
