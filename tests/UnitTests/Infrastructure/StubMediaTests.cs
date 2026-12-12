using Infrastructure.Media;
using Infrastructure.Storage;

namespace UnitTests.Infrastructure;

public sealed class StubMediaTests
{
    [Fact]
    public async Task StubFrameExtractor_EmiteFramesEmOrdemComPasso()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"frames-{Guid.NewGuid():N}");
        try
        {
            var extractor = new StubFrameExtractor();
            var indices = new List<int>();

            await foreach (var frame in extractor.ExtractSampledFramesAsync("/tmp/source", dir, 30))
            {
                Assert.True(new FileInfo(frame.Path).Length > 0);
                indices.Add(frame.SourceIndex);
                if (indices.Count == 3)
                {
                    break;
                }
            }

            Assert.Equal([0, 30, 60], indices);

            var ate = new List<int>();
            await foreach (var frame in extractor.ExtractSampledFramesAsync("/tmp/source", dir, 12_000_000))
            {
                ate.Add(frame.SourceIndex);
            }

            Assert.Equal([0, 12_000_000, 24_000_000], ate);
        }
        finally
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
    }

    [Fact]
    public async Task StubOriginalDownloader_EscreveArquivo()
    {
        var path = Path.Combine(Path.GetTempPath(), $"orig-{Guid.NewGuid():N}.bin");
        try
        {
            var downloader = new StubOriginalDownloader();
            await downloader.DownloadToFileAsync("https://signed.read", path);

            Assert.True(File.Exists(path));
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }
}
