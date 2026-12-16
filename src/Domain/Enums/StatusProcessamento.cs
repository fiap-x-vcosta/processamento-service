namespace Domain.Enums;

public enum StatusProcessamento
{
    Enfileirado = 0,
    ExtraindoFrames = 1,
    CriandoZip = 2,
    CancelamentoSolicitado = 3,
    Sucesso = 4,
    Falha = 5,
    Cancelado = 6
}
