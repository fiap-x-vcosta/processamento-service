using System.IO.Compression;
using Application.Abstractions.Media;
using Application.Abstractions.Messaging;
using Application.Abstractions.Persistence;
using Application.Abstractions.Storage;
using Application.Logging;
using Application.Options;
using Domain.Enums;
using MediatR;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Application.UseCases.Processamento.Commands.ExecutarProcessamento;

public sealed class ExecutarProcessamentoCommandHandler(
    IProcessamentoRepository processamentos,
    IOutboxRepository outbox,
    IUnitOfWork unitOfWork,
    IObjectStorage storage,
    IOriginalDownloader downloader,
    IFrameExtractor frameExtractor,
    IProcessamentoEventFactory eventFactory,
    IOptions<StorageOptions> storageOptions,
    IOptions<CheckpointOptions> checkpointOptions,
    IOptions<WorkerOptions> workerOptions,
    ILogger<ExecutarProcessamentoCommandHandler> logger)
    : IRequestHandler<ExecutarProcessamentoCommand>
{
    public async Task Handle(ExecutarProcessamentoCommand request, CancellationToken cancellationToken)
    {
        var entity = await processamentos.GetByVideoIdAsync(request.VideoId, cancellationToken);
        if (entity is null || entity.EstaTerminal())
        {
            return;
        }

        var agora = DateTimeOffset.UtcNow;
        if (entity.Status is StatusProcessamento.CancelamentoSolicitado)
        {
            await FinalizarCanceladoAsync(entity, agora, cancellationToken);
            return;
        }

        if (string.IsNullOrWhiteSpace(entity.SignedReadUrl))
        {
            await FinalizarFalhaAsync(entity, "URL assinada do original ausente.", agora, cancellationToken);
            return;
        }

        var workDir = Path.Combine(Path.GetTempPath(), $"proc-{entity.VideoId:N}");
        Directory.CreateDirectory(workDir);
        var sourcePath = Path.Combine(workDir, "original");
        try
        {
            await downloader.DownloadToFileAsync(entity.SignedReadUrl, sourcePath, cancellationToken);

            if (await TryAbortIfCancelRequestedAsync(entity, cancellationToken))
            {
                return;
            }

            DateTimeOffset? inicioExtracao = null;
            if (!entity.ExtracaoCompleta)
            {
                inicioExtracao = DateTimeOffset.UtcNow;
                if (!await ExtrairFramesAsync(entity, sourcePath, Path.Combine(workDir, "frames"), cancellationToken))
                {
                    return;
                }
            }

            if (await TryAbortIfCancelRequestedAsync(entity, cancellationToken))
            {
                return;
            }

            if (entity.Status is StatusProcessamento.ExtraindoFrames)
            {
                var agoraCriandoZip = DateTimeOffset.UtcNow;
                if (inicioExtracao is { } inicio)
                {
                    var duracaoExtracao = Math.Round((agoraCriandoZip - inicio).TotalSeconds, 3);
                    using (DomainLogScope.Begin(
                               logger,
                               ObservabilityEventNames.FaseExtraindoFrames,
                               entity.VideoId,
                               duracaoExtracao,
                               entity.RazaoPorDuracaoVideo(duracaoExtracao),
                               entity.SegundosPorMb(duracaoExtracao)))
                    {
                        logger.LogInformation(
                            "Fase extraindo frames concluída em {DuracaoSegundos}s",
                            duracaoExtracao);
                    }
                }

                if (!await processamentos.TryMarcarCriandoZipSeExtraindoFramesAsync(
                        entity.VideoId,
                        agoraCriandoZip,
                        cancellationToken))
                {
                    if (await TryAbortIfCancelRequestedAsync(entity, cancellationToken))
                    {
                        return;
                    }

                    return;
                }

                entity.MarcarCriandoZip(agoraCriandoZip);
                await outbox.AddAsync(eventFactory.CriandoZip(entity, agoraCriandoZip), cancellationToken);
                await unitOfWork.SaveChangesAsync(cancellationToken);
            }

            if (await TryAbortIfCancelRequestedAsync(entity, cancellationToken))
            {
                return;
            }

            await GerarZipEConcluirAsync(entity, workDir, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            using (DomainLogScope.Begin(logger, ObservabilityEventNames.JobFalha, request.VideoId))
            {
                logger.LogError(ex, "Falha ao processar o job");
            }

            entity = await processamentos.GetByVideoIdAsync(request.VideoId, cancellationToken) ?? entity;
            if (entity.EstaTerminal())
            {
                return;
            }

            var donoNoBanco = await processamentos.GetDonoDoLeaseAsync(request.VideoId, cancellationToken);
            if (!string.Equals(donoNoBanco, workerOptions.Value.InstanceId, StringComparison.Ordinal))
            {
                return;
            }

            agora = DateTimeOffset.UtcNow;
            entity.IncrementarTentativa(agora);
            entity.LiberarLease(agora);
            if (entity.Tentativas >= workerOptions.Value.MaxAttempts)
            {
                await FinalizarFalhaAsync(entity, MotivoFalhaUsuario.FromException(ex), agora, cancellationToken);
            }
            else
            {
                await unitOfWork.SaveChangesAsync(cancellationToken);
            }
        }
        finally
        {
            TryDeleteDirectory(workDir, request.VideoId);
        }
    }

    private async Task<bool> ExtrairFramesAsync(
        Domain.Entities.Processamento entity,
        string sourcePath,
        string framesDir,
        CancellationToken cancellationToken)
    {
        var samplesSinceCheckpoint = 0;
        var everyN = Math.Max(1, checkpointOptions.Value.EveryNFrames);
        var bucket = storageOptions.Value.FramesBucket;

        if (await TryAbortIfCancelRequestedAsync(entity, cancellationToken)
            || !await TryRenovarLeaseAsync(entity, cancellationToken))
        {
            return false;
        }

        var verificado = true;
        await foreach (var frame in frameExtractor.ExtractSampledFramesAsync(
                           sourcePath,
                           framesDir,
                           Domain.Entities.Processamento.FramesPorAmostra,
                           cancellationToken))
        {
            if (frame.SourceIndex < entity.ProximoFrameFonte)
            {
                File.Delete(frame.Path);
                continue;
            }

            if (!verificado
                && (await TryAbortIfCancelRequestedAsync(entity, cancellationToken)
                    || !await TryRenovarLeaseAsync(entity, cancellationToken)))
            {
                return false;
            }

            verificado = false;
            var indice = entity.ProximoFrameFonte;
            if (frame.SourceIndex != indice)
            {
                throw new InvalidOperationException(
                    $"ffmpeg entregou o frame {frame.SourceIndex}, esperado {indice}.");
            }

            var objectKey = entity.FrameObjectKey(indice);
            if (!await storage.ExistsAsync(bucket, objectKey, cancellationToken))
            {
                if (await TryAbortIfCancelRequestedAsync(entity, cancellationToken))
                {
                    return false;
                }

                await using (var fs = File.OpenRead(frame.Path))
                {
                    await storage.UploadAsync(bucket, objectKey, fs, "image/jpeg", cancellationToken);
                }
            }

            File.Delete(frame.Path);

            if (await TryAbortIfCancelRequestedAsync(entity, cancellationToken))
            {
                return false;
            }

            var eraPrimeiro = entity.UltimoFrameProcessado < 0;
            entity.ConfirmarFrameFonte(indice, DateTimeOffset.UtcNow);
            if (eraPrimeiro)
            {
                await outbox.AddAsync(
                    eventFactory.Iniciado(entity, DateTimeOffset.UtcNow),
                    cancellationToken);
                using (DomainLogScope.Begin(logger, ObservabilityEventNames.JobIniciado, entity.VideoId))
                {
                    logger.LogInformation("Processamento iniciado");
                }
            }

            samplesSinceCheckpoint++;
            if (eraPrimeiro || samplesSinceCheckpoint >= everyN || entity.ExtracaoCompleta)
            {
                if (await TryAbortIfCancelRequestedAsync(entity, cancellationToken))
                {
                    return false;
                }

                await unitOfWork.SaveChangesAsync(cancellationToken);
                samplesSinceCheckpoint = 0;
            }

            if (entity.ExtracaoCompleta)
            {
                break;
            }
        }

        if (!entity.ExtracaoCompleta)
        {
            throw new InvalidOperationException("ffmpeg terminou sem extrair todas as amostras previstas.");
        }

        return true;
    }

    private async Task GerarZipEConcluirAsync(
        Domain.Entities.Processamento entity,
        string workDir,
        CancellationToken cancellationToken)
    {
        var inicioZip = DateTimeOffset.UtcNow;
        var bucket = storageOptions.Value.FramesBucket;
        var zipPath = Path.Combine(workDir, "frames.zip");
        await using (var zipFs = File.Create(zipPath))
        using (var archive = new ZipArchive(zipFs, ZipArchiveMode.Create))
        {
            for (var indice = 0; indice < entity.TotalFrames; indice += Domain.Entities.Processamento.FramesPorAmostra)
            {
                if (indice > entity.UltimoFrameProcessado)
                {
                    break;
                }

                if (await TryAbortIfCancelRequestedAsync(entity, cancellationToken)
                    || !await TryRenovarLeaseAsync(entity, cancellationToken))
                {
                    return;
                }

                var objectKey = entity.FrameObjectKey(indice);
                await using var frameStream = await storage.OpenReadAsync(bucket, objectKey, cancellationToken);
                var entry = archive.CreateEntry($"{indice}.jpg", CompressionLevel.Fastest);
                await using var entryStream = entry.Open();
                await frameStream.CopyToAsync(entryStream, cancellationToken);
            }
        }

        if (await TryAbortIfCancelRequestedAsync(entity, cancellationToken)
            || !await TryRenovarLeaseAsync(entity, cancellationToken))
        {
            return;
        }

        await using (var zipUpload = File.OpenRead(zipPath))
        {
            await storage.UploadAsync(
                bucket,
                entity.ZipObjectKey,
                zipUpload,
                "application/zip",
                cancellationToken);
        }

        if (await TryAbortIfCancelRequestedAsync(entity, cancellationToken)
            || !await TryRenovarLeaseAsync(entity, cancellationToken))
        {
            return;
        }

        var agora = DateTimeOffset.UtcNow;
        if (!await processamentos.TryMarcarSucessoSeCriandoZipAsync(entity.VideoId, agora, cancellationToken))
        {
            if (await TryAbortIfCancelRequestedAsync(entity, cancellationToken))
            {
                return;
            }

            return;
        }

        entity.MarcarSucesso(agora);
        entity.LimparSignedReadUrl(agora);
        await outbox.AddAsync(eventFactory.Sucesso(entity, agora), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var duracaoZip = Math.Round((agora - inicioZip).TotalSeconds, 3);
        using (DomainLogScope.Begin(
                   logger,
                   ObservabilityEventNames.FaseCriandoZip,
                   entity.VideoId,
                   duracaoZip,
                   entity.RazaoPorDuracaoVideo(duracaoZip),
                   entity.SegundosPorMb(duracaoZip)))
        {
            logger.LogInformation("Fase criando zip concluída em {DuracaoSegundos}s", duracaoZip);
        }

        var duracaoSegundos = Math.Round((agora - entity.CriadoEm).TotalSeconds, 3);
        using (DomainLogScope.Begin(
                   logger,
                   ObservabilityEventNames.JobSucesso,
                   entity.VideoId,
                   duracaoSegundos,
                   entity.RazaoPorDuracaoVideo(duracaoSegundos),
                   entity.SegundosPorMb(duracaoSegundos)))
        {
            logger.LogInformation("Processamento concluído com sucesso em {DuracaoSegundos}s", duracaoSegundos);
        }

        await LimparFramesAsync(entity, cancellationToken);
    }

    private async Task<bool> TryRenovarLeaseAsync(
        Domain.Entities.Processamento entity,
        CancellationToken cancellationToken)
    {
        var dono = workerOptions.Value.InstanceId;
        var agora = DateTimeOffset.UtcNow;
        var leaseAte = agora.AddSeconds(Math.Max(30, workerOptions.Value.LeaseSeconds));

        if (await processamentos.RenovarLeaseAsync(entity.VideoId, dono, agora, leaseAte, cancellationToken))
        {
            entity.RenovarLease(dono, agora, leaseAte);
            return true;
        }

        using (DomainLogScope.Begin(logger, ObservabilityEventNames.JobLeasePerdido, entity.VideoId))
        {
            logger.LogWarning("Lease do processamento perdido; execução interrompida");
        }

        return false;
    }

    private async Task<bool> TryAbortIfCancelRequestedAsync(
        Domain.Entities.Processamento entity,
        CancellationToken cancellationToken)
    {
        if (entity.Status is StatusProcessamento.CancelamentoSolicitado)
        {
            await FinalizarCanceladoAsync(entity, DateTimeOffset.UtcNow, cancellationToken);
            return true;
        }

        var statusDb = await processamentos.GetStatusAsync(entity.VideoId, cancellationToken);
        if (statusDb is StatusProcessamento.Cancelado)
        {
            return true;
        }

        if (statusDb is not StatusProcessamento.CancelamentoSolicitado)
        {
            return false;
        }

        if (entity.Status is StatusProcessamento.Enfileirado
            or StatusProcessamento.ExtraindoFrames
            or StatusProcessamento.CriandoZip)
        {
            entity.SolicitarCancelamento(DateTimeOffset.UtcNow);
        }

        await FinalizarCanceladoAsync(entity, DateTimeOffset.UtcNow, cancellationToken);
        return true;
    }

    private async Task FinalizarCanceladoAsync(
        Domain.Entities.Processamento entity,
        DateTimeOffset agora,
        CancellationToken cancellationToken)
    {
        if (!await processamentos.TryMarcarCanceladoSeNaoTerminalAsync(
                entity.VideoId,
                agora,
                cancellationToken))
        {
            return;
        }

        entity.MarcarCancelado(agora);
        entity.LimparSignedReadUrl(agora);
        await outbox.AddAsync(eventFactory.Cancelado(entity, agora), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        using (DomainLogScope.Begin(logger, ObservabilityEventNames.JobCancelado, entity.VideoId))
        {
            logger.LogInformation("Processamento cancelado");
        }

        await LimparFramesAsync(entity, cancellationToken);
    }

    private async Task FinalizarFalhaAsync(
        Domain.Entities.Processamento entity,
        string motivo,
        DateTimeOffset agora,
        CancellationToken cancellationToken)
    {
        if (!await processamentos.TryMarcarFalhaSeNaoTerminalAsync(
                entity.VideoId,
                motivo,
                agora,
                cancellationToken))
        {
            return;
        }

        entity.MarcarFalha(motivo, agora);
        entity.LimparSignedReadUrl(agora);
        await outbox.AddAsync(eventFactory.Falha(entity, motivo, agora), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        using (DomainLogScope.Begin(logger, ObservabilityEventNames.JobFalha, entity.VideoId))
        {
            logger.LogWarning("Processamento finalizado com falha");
        }

        await LimparFramesAsync(entity, cancellationToken);
    }

    private async Task LimparFramesAsync(
        Domain.Entities.Processamento entity,
        CancellationToken cancellationToken)
    {
        var bucket = storageOptions.Value.FramesBucket;
        for (var indice = 0; indice < entity.TotalFrames; indice += Domain.Entities.Processamento.FramesPorAmostra)
        {
            await storage.DeleteAsync(bucket, entity.FrameObjectKey(indice), cancellationToken);
        }
    }

    private void TryDeleteDirectory(string path, Guid videoId)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch (Exception ex)
        {
            using (DomainLogScope.Begin(logger, ObservabilityEventNames.TempLimpezaFalhou, videoId))
            {
                logger.LogWarning(ex, "Falha ao limpar diretório temporário do processamento");
            }
        }
    }
}
