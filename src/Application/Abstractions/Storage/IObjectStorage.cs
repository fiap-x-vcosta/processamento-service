namespace Application.Abstractions.Storage;

public interface IObjectStorage
{
    Task UploadAsync(
        string bucket,
        string objectKey,
        Stream content,
        string contentType,
        CancellationToken cancellationToken = default);

    Task<Stream> OpenReadAsync(
        string bucket,
        string objectKey,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        string bucket,
        string objectKey,
        CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(
        string bucket,
        string objectKey,
        CancellationToken cancellationToken = default);

    Task<string> CreateSignedReadUrlAsync(
        string bucket,
        string objectKey,
        TimeSpan ttl,
        CancellationToken cancellationToken = default);
}
