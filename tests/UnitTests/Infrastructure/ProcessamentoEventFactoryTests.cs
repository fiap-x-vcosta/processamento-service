using BuildingBlocks.Events;
using Domain.Entities;
using Infrastructure.Messaging;

namespace UnitTests.Infrastructure;

public sealed class ProcessamentoEventFactoryTests
{
    [Fact]
    public void CancelamentoSolicitado_SerializaEnvelope()
    {
        var entity = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 50, DateTimeOffset.UtcNow);
        var factory = new ProcessamentoEventFactory();
        var message = factory.CancelamentoSolicitado(entity, DateTimeOffset.UtcNow);

        Assert.Equal(EventTypes.CancelamentoSolicitado, message.Type);
        Assert.Contains("videoId", message.Payload, StringComparison.Ordinal);
        Assert.Contains("requestedAt", message.Payload, StringComparison.Ordinal);
    }
}
