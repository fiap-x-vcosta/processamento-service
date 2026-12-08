using MediatR;

namespace Application.UseCases.Processamento.Queries.ObterZipUrl;

public sealed class ObterZipUrlQuery : IRequest<ObterZipUrlResult>
{
    public required Guid VideoId { get; init; }

    public required Guid UserId { get; init; }
}

public sealed class ObterZipUrlResult
{
    public required Guid VideoId { get; init; }

    public required string SignedUrl { get; init; }
}
