using System.Runtime.CompilerServices;
using Application.Abstractions.Media;

namespace Infrastructure.Media;

public sealed class StubFrameExtractor : IFrameExtractor
{
    private const int MaxSourceIndex = 36_000_000;

    private static readonly byte[] JpegStub =
    [
        0xFF, 0xD8, 0xFF, 0xD9
    ];

    public async IAsyncEnumerable<ExtractedFrame> ExtractSampledFramesAsync(
        string sourcePath,
        string outputDirectory,
        int frameStep,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(frameStep, 1);
        Directory.CreateDirectory(outputDirectory);

        for (var indice = 0; indice < MaxSourceIndex; indice += frameStep)
        {
            var path = Path.Combine(outputDirectory, $"{indice}.jpg");
            await File.WriteAllBytesAsync(path, JpegStub, cancellationToken);
            yield return new ExtractedFrame(indice, path);
        }
    }
}
