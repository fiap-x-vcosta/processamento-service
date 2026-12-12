using System.Runtime.CompilerServices;
using Application.Abstractions.Media;

namespace UnitTests.Application;

internal sealed class FakeFrameExtractor(int totalFrames, IReadOnlyList<int>? sequencia = null) : IFrameExtractor
{
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xD9];

    public List<int> Emitted { get; } = [];

    public bool Encerrado { get; private set; }

    public async IAsyncEnumerable<ExtractedFrame> ExtractSampledFramesAsync(
        string sourcePath,
        string outputDirectory,
        int frameStep,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(outputDirectory);
        try
        {
            foreach (var indice in sequencia ?? Enumerable.Range(0, (totalFrames + frameStep - 1) / frameStep).Select(i => i * frameStep))
            {
                var path = Path.Combine(outputDirectory, $"{indice}.jpg");
                await File.WriteAllBytesAsync(path, Jpeg, cancellationToken);
                Emitted.Add(indice);
                yield return new ExtractedFrame(indice, path);
            }
        }
        finally
        {
            Encerrado = true;
        }
    }
}
