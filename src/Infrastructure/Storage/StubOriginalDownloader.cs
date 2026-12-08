using Application.Abstractions.Storage;

namespace Infrastructure.Storage;

public sealed class StubOriginalDownloader : IOriginalDownloader
{
    public Task DownloadToFileAsync(
        string signedReadUrl,
        string destinationPath,
        CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);
        return File.WriteAllBytesAsync(destinationPath, [0x00, 0x01, 0x02], cancellationToken);
    }
}
