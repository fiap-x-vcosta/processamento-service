using Infrastructure.Media;
using Infrastructure.Storage;

namespace UnitTests.Infrastructure;

public sealed class StubMediaTests
{
    [Fact]
    public async Task StubFrameExtractor_EscreveJpeg()
    {
        var path = Path.Combine(Path.GetTempPath(), $"frame-{Guid.NewGuid():N}.jpg");
        try
        {
            var extractor = new StubFrameExtractor();
            await extractor.ExtractFrameJpegAsync("/tmp/source", 0, path);

            Assert.True(File.Exists(path));
            Assert.True(new FileInfo(path).Length > 0);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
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
