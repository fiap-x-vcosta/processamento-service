using Application.Abstractions.Persistence;
using Application.Abstractions.Storage;
using Application.Options;
using Domain.Enums;
using Domain.Exceptions;
using MediatR;
using Microsoft.Extensions.Options;

namespace Application.UseCases.Processamento.Queries.ObterZipUrl;

public sealed class ObterZipUrlQueryHandler(
    IProcessamentoRepository processamentos,
    IObjectStorage storage,
    IOptions<StorageOptions> options)
    : IRequestHandler<ObterZipUrlQuery, ObterZipUrlResult>
{
    public async Task<ObterZipUrlResult> Handle(
        ObterZipUrlQuery request,
        CancellationToken cancellationToken)
    {
        var entity = await processamentos.GetByVideoIdAsync(request.VideoId, cancellationToken)
            ?? throw new DomainNotFoundException("Processamento não encontrado.");

        if (entity.UserId != request.UserId)
        {
            throw new DomainNotFoundException("Processamento não encontrado.");
        }

        if (entity.Status is not StatusProcessamento.Sucesso)
        {
            throw new BusinessRuleException("Zip disponível somente após sucesso.");
        }

        var exists = await storage.ExistsAsync(
            options.Value.FramesBucket,
            entity.ZipObjectKey,
            cancellationToken);
        if (!exists)
        {
            throw new DomainNotFoundException("Zip não encontrado.");
        }

        var url = await storage.CreateSignedReadUrlAsync(
            options.Value.FramesBucket,
            entity.ZipObjectKey,
            TimeSpan.FromDays(options.Value.SignedReadUrlDays),
            cancellationToken);

        return new ObterZipUrlResult
        {
            VideoId = entity.VideoId,
            SignedUrl = url
        };
    }
}
