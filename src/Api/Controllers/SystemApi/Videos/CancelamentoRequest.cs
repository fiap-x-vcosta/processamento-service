namespace Api.Controllers.SystemApi.Videos;

public sealed class CancelamentoRequest
{
    public Guid VideoId { get; set; }

    public Guid UserId { get; set; }
}
