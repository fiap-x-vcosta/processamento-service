namespace Application.Options;

public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    public string FramesBucket { get; set; } = "fiap-x-processamento-frames";

    public int SignedReadUrlDays { get; set; } = 7;

    public string? EmulatorHost { get; set; }
}
