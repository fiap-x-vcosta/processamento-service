using Application.Abstractions.Persistence;
using Application.Logging;
using Application.Options;
using Application.UseCases.Processamento.Commands.ExecutarProcessamento;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Infrastructure.Workers;

public sealed class ProcessamentoWorkerHostedService(
    IServiceScopeFactory scopeFactory,
    IOptions<WorkerOptions> workerOptions,
    ILogger<ProcessamentoWorkerHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var claimed = await ClaimAndProcessAsync(stoppingToken);
                if (!claimed)
                {
                    await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                using (DomainLogScope.Begin(logger, ObservabilityEventNames.WorkerLoopFalhou))
                {
                    logger.LogError(ex, "Falha no loop do worker de processamento");
                }

                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }

    private async Task<bool> ClaimAndProcessAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IProcessamentoRepository>();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
        var options = workerOptions.Value;

        var agora = DateTimeOffset.UtcNow;
        var validoAte = agora.AddSeconds(Math.Max(30, options.LeaseSeconds));
        var entity = await repo.ClaimNextAsync(options.InstanceId, agora, validoAte, cancellationToken);
        if (entity is null)
        {
            return false;
        }

        await mediator.Send(new ExecutarProcessamentoCommand(entity.VideoId), cancellationToken);
        return true;
    }
}
