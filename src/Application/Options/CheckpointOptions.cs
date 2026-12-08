namespace Application.Options;

public sealed class CheckpointOptions
{
    public const string SectionName = "Checkpoint";

    public int EveryNFrames { get; set; } = 10;
}
