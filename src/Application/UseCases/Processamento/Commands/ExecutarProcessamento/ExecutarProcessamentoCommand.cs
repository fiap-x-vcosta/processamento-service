using MediatR;

namespace Application.UseCases.Processamento.Commands.ExecutarProcessamento;

public sealed record ExecutarProcessamentoCommand(Guid VideoId) : IRequest;
