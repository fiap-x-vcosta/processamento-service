using Application.Abstractions.Media;

namespace Infrastructure.Media;

public sealed class StubFrameExtractor : IFrameExtractor
{
    private static readonly byte[] JpegStub =
    [
        0xFF, 0xD8, 0xFF, 0xD9
    ];

    public Task ExtractFrameJpegAsync(
        string sourcePath,
        int frameIndex,
        string outputPath,
        CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
        return File.WriteAllBytesAsync(outputPath, JpegStub, cancellationToken);
    }
}
