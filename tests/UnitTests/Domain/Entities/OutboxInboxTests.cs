using Domain.Entities;

namespace UnitTests.Domain.Entities;

public sealed class OutboxInboxTests
{
    [Fact]
    public void OutboxMessage_Create_E_MarkPublished_Idempotente()
    {
        var occurred = DateTimeOffset.UtcNow;
        var msg = OutboxMessage.Create(
            Guid.NewGuid(),
            "processamento-video-atualizado",
            1,
            occurred,
            "{}");

        var published = occurred.AddSeconds(1);
        msg.MarkPublished(published);
        msg.MarkPublished(published.AddSeconds(5));

        Assert.Equal(published, msg.PublishedAt);
        Assert.Equal("processamento-video-atualizado", msg.Type);
    }

    [Fact]
    public void InboxMessage_Create_PersisteEventId()
    {
        var eventId = Guid.NewGuid();
        var at = DateTimeOffset.UtcNow;

        var inbox = InboxMessage.Create(eventId, at);

        Assert.Equal(eventId, inbox.EventId);
        Assert.Equal(at, inbox.ProcessedAt);
    }
}
