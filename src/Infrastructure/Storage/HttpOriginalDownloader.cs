using Application.Abstractions.Storage;

namespace Infrastructure.Storage;

public sealed class HttpOriginalDownloader(HttpClient httpClient) : IOriginalDownloader
{
    public async Task DownloadToFileAsync(
        string signedReadUrl,
        string destinationPath,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(signedReadUrl);
        Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);

        await using var remote = await httpClient.GetStreamAsync(signedReadUrl, cancellationToken);
        await using var local = File.Create(destinationPath);
        await remote.CopyToAsync(local, cancellationToken);
    }
}
