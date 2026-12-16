using BuildingBlocks.Events;
using BuildingBlocks.Http.Correlation;
using Domain.Entities;
using Infrastructure.Messaging;

namespace UnitTests.Infrastructure;

public sealed class ProcessamentoEventFactoryTests
{
    [Fact]
    public void CancelamentoSolicitado_SerializaEnvelope()
    {
        var entity = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 50, "https://signed.read", DateTimeOffset.UtcNow);
        var factory = new ProcessamentoEventFactory();
        var message = factory.CancelamentoSolicitado(entity, DateTimeOffset.UtcNow);

        Assert.Equal(EventTypes.CancelamentoSolicitado, message.Type);
        Assert.Contains("videoId", message.Payload, StringComparison.Ordinal);
        Assert.Contains("requestedAt", message.Payload, StringComparison.Ordinal);
    }

    [Fact]
    public void Iniciado_SerializaStatus()
    {
        var entity = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 50, "https://signed.read", DateTimeOffset.UtcNow);
        entity.ConfirmarFrameFonte(0, DateTimeOffset.UtcNow);
        var message = new ProcessamentoEventFactory().Iniciado(entity, DateTimeOffset.UtcNow);

        Assert.Equal(EventTypes.ProcessamentoVideoAtualizado, message.Type);
        Assert.Contains("iniciado", message.Payload, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void CriandoZip_SerializaStatus()
    {
        var entity = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 30, "https://signed.read", DateTimeOffset.UtcNow);
        entity.ConfirmarFrameFonte(0, DateTimeOffset.UtcNow);
        entity.MarcarCriandoZip(DateTimeOffset.UtcNow);
        var message = new ProcessamentoEventFactory().CriandoZip(entity, DateTimeOffset.UtcNow);

        Assert.Equal(EventTypes.ProcessamentoVideoAtualizado, message.Type);
        Assert.Contains("criandoZip", message.Payload, StringComparison.Ordinal);
    }

    [Fact]
    public void Sucesso_IncluiZipObjectKey()
    {
        var entity = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 30, "https://signed.read", DateTimeOffset.UtcNow);
        entity.ConfirmarFrameFonte(0, DateTimeOffset.UtcNow);
        entity.MarcarCriandoZip(DateTimeOffset.UtcNow);
        entity.MarcarSucesso(DateTimeOffset.UtcNow);
        var message = new ProcessamentoEventFactory().Sucesso(entity, DateTimeOffset.UtcNow);

        Assert.Contains("frames.zip", message.Payload, StringComparison.Ordinal);
        Assert.Contains("sucesso", message.Payload, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Falha_IncluiMotivo()
    {
        var entity = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 50, "https://signed.read", DateTimeOffset.UtcNow);
        var message = new ProcessamentoEventFactory().Falha(entity, "boom", DateTimeOffset.UtcNow);

        Assert.Contains("boom", message.Payload, StringComparison.Ordinal);
        Assert.Contains("falha", message.Payload, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Cancelado_SerializaStatus()
    {
        var entity = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 50, "https://signed.read", DateTimeOffset.UtcNow);
        entity.MarcarCancelado(DateTimeOffset.UtcNow);
        var message = new ProcessamentoEventFactory().Cancelado(entity, DateTimeOffset.UtcNow);

        Assert.Contains("cancelado", message.Payload, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Envelope_UsaVersaoAtualECorrelationIdDoContexto()
    {
        var entity = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 50, "https://signed.read", DateTimeOffset.UtcNow);

        using (CorrelationContext.Begin("corr-123"))
        {
            var message = new ProcessamentoEventFactory().Cancelado(entity, DateTimeOffset.UtcNow);

            Assert.Equal(EventVersions.Current, message.Version);
            Assert.Contains("\"correlationId\":\"corr-123\"", message.Payload, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Envelope_SemContexto_GeraCorrelationIdGuidN()
    {
        var entity = Processamento.Criar(Guid.NewGuid(), Guid.NewGuid(), 50, "https://signed.read", DateTimeOffset.UtcNow);

        var message = new ProcessamentoEventFactory().CancelamentoSolicitado(entity, DateTimeOffset.UtcNow);
        var envelope = EventJson.Deserialize<CancelamentoSolicitadoData>(message.Payload);

        Assert.Equal(EventVersions.Current, message.Version);
        Assert.NotNull(envelope);
        Assert.True(Guid.TryParseExact(envelope.CorrelationId, "N", out _));
    }
}
