namespace Application.Abstractions.Storage;

public interface IOriginalDownloader
{
    Task DownloadToFileAsync(
        string signedReadUrl,
        string destinationPath,
        CancellationToken cancellationToken = default);
}
