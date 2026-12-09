namespace Infrastructure.Options;

public sealed class HostingOptions
{
    public const string SectionName = "Hosting";

    public bool RunWorkers { get; set; } = true;

    public bool MigrateOnStartup { get; set; } = true;

    public bool ConsumeUploadVideo { get; set; } = true;

    public bool ConsumeCancelamento { get; set; } = true;

    public string UploadVideoSubscriptionId { get; set; } = "processamento-upload-video-atualizado";

    public string CancelamentoSubscriptionId { get; set; } = "processamento-cancelamento-solicitado";
}
