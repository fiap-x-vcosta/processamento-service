using Application.Abstractions.Persistence;
using Application.Logging;
using Domain.Entities;
using BuildingBlocks.Events;
using BuildingBlocks.Messaging;
using BuildingBlocks.Tracing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Workers;

public sealed class OutboxRelayHostedService(
    IServiceScopeFactory scopeFactory,
    IPubSubTransport transport,
    IMessageTracePropagator tracePropagator,
    ILogger<OutboxRelayHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await PublishBatchAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                using (DomainLogScope.Begin(logger, ObservabilityEventNames.WorkerOutboxFalhou))
                {
                    logger.LogError(ex, "Falha no relay da outbox");
                }
            }

            await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
        }
    }

    private async Task PublishBatchAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var outbox = scope.ServiceProvider.GetRequiredService<IOutboxRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            var unpublished = await outbox.ListUnpublishedAsync(20, cancellationToken);
            foreach (var message in unpublished)
            {
                await PublishAsync(message, unitOfWork, cancellationToken);
            }
        }
        finally
        {
            await transaction.CommitAsync(CancellationToken.None);
        }
    }

    private async Task PublishAsync(
        OutboxMessage message,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        var topicId = message.Type switch
        {
            EventTypes.CancelamentoSolicitado => TopicIds.CancelamentoSolicitado,
            EventTypes.ProcessamentoVideoAtualizado => TopicIds.ProcessamentoVideoAtualizado,
            _ => message.Type
        };

        var attributes = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [PubSubAttributeNames.EventType] = message.Type
        };

        if (message.Type == EventTypes.ProcessamentoVideoAtualizado)
        {
            var envelope = EventJson.Deserialize<ProcessamentoVideoAtualizadoData>(message.Payload);
            if (envelope?.Data is not null)
            {
                attributes["status"] = JsonCamel(envelope.Data.Status);
            }

            AddCorrelationId(attributes, envelope?.CorrelationId);
        }
        else if (message.Type == EventTypes.CancelamentoSolicitado)
        {
            var envelope = EventJson.Deserialize<CancelamentoSolicitadoData>(message.Payload);
            AddCorrelationId(attributes, envelope?.CorrelationId);
        }

        tracePropagator.Inject(attributes, topicId);
        await transport.PublishAsync(
            topicId,
            message.Payload,
            attributes,
            cancellationToken);

        message.MarkPublished(DateTimeOffset.UtcNow);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private static void AddCorrelationId(Dictionary<string, string> attributes, string? correlationId)
    {
        if (!string.IsNullOrWhiteSpace(correlationId))
        {
            attributes[PubSubAttributeNames.CorrelationId] = correlationId;
        }
    }

    private static string JsonCamel<TEnum>(TEnum value) where TEnum : struct, Enum
    {
        var name = value.ToString();
        return string.IsNullOrEmpty(name)
            ? name
            : char.ToLowerInvariant(name[0]) + name[1..];
    }
}
