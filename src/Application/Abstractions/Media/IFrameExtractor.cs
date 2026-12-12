namespace Application.Abstractions.Media;

public interface IFrameExtractor
{
    IAsyncEnumerable<ExtractedFrame> ExtractSampledFramesAsync(
        string sourcePath,
        string outputDirectory,
        int frameStep,
        CancellationToken cancellationToken = default);
}

public sealed record ExtractedFrame(int SourceIndex, string Path);
