using Application.Abstractions.Persistence;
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
                logger.LogError(ex, "Falha no relay da outbox");
            }

            await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
        }
    }

    private async Task PublishBatchAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var outbox = scope.ServiceProvider.GetRequiredService<IOutboxRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var unpublished = await outbox.ListUnpublishedAsync(20, cancellationToken);

        foreach (var message in unpublished)
        {
            var topicId = message.Type switch
            {
                EventTypes.CancelamentoSolicitado => TopicIds.CancelamentoSolicitado,
                EventTypes.ProcessamentoVideoAtualizado => TopicIds.ProcessamentoVideoAtualizado,
                _ => message.Type
            };

            var attributes = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["eventType"] = message.Type
            };

            if (message.Type == EventTypes.ProcessamentoVideoAtualizado)
            {
                var envelope = EventJson.Deserialize<ProcessamentoVideoAtualizadoData>(message.Payload);
                if (envelope?.Data is not null)
                {
                    attributes["status"] = JsonCamel(envelope.Data.Status);
                }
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
    }

    private static string JsonCamel<TEnum>(TEnum value) where TEnum : struct, Enum
    {
        var name = value.ToString();
        return string.IsNullOrEmpty(name)
            ? name
            : char.ToLowerInvariant(name[0]) + name[1..];
    }
}
