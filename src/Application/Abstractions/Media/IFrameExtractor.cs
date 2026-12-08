namespace Application.Abstractions.Media;

public interface IFrameExtractor
{
    Task ExtractFrameJpegAsync(
        string sourcePath,
        int frameIndex,
        string outputPath,
        CancellationToken cancellationToken = default);
}
