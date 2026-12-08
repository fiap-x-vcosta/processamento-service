using Application.Abstractions.Storage;
using Application.Options;
using Google.Apis.Auth.OAuth2;
using Google.Cloud.Storage.V1;
using Microsoft.Extensions.Options;

namespace Infrastructure.Storage;

public sealed class GcsObjectStorage : IObjectStorage
{
    private readonly StorageClient _client;
    private readonly UrlSigner? _urlSigner;
    private readonly string? _emulatorHost;

    public GcsObjectStorage(IOptions<StorageOptions> options)
    {
        _emulatorHost = string.IsNullOrWhiteSpace(options.Value.EmulatorHost)
            ? null
            : options.Value.EmulatorHost.TrimEnd('/');
        if (_emulatorHost is not null)
        {
            var builder = new StorageClientBuilder
            {
                UnauthenticatedAccess = true,
                BaseUri = _emulatorHost + "/storage/v1/"
            };
            _client = builder.Build();
            _urlSigner = null;
        }
        else
        {
            _client = StorageClient.Create();
            _urlSigner = UrlSigner.FromCredential(GoogleCredential.GetApplicationDefault());
        }
    }

    public async Task UploadAsync(
        string bucket,
        string objectKey,
        Stream content,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        await _client.UploadObjectAsync(
            bucket,
            objectKey,
            contentType,
            content,
            cancellationToken: cancellationToken);
    }

    public async Task<Stream> OpenReadAsync(
        string bucket,
        string objectKey,
        CancellationToken cancellationToken = default)
    {
        var ms = new MemoryStream();
        await _client.DownloadObjectAsync(bucket, objectKey, ms, cancellationToken: cancellationToken);
        ms.Position = 0;
        return ms;
    }

    public async Task DeleteAsync(
        string bucket,
        string objectKey,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await _client.DeleteObjectAsync(bucket, objectKey, cancellationToken: cancellationToken);
        }
        catch (Google.GoogleApiException ex) when (ex.Error?.Code == 404)
        {
        }
    }

    public async Task<bool> ExistsAsync(
        string bucket,
        string objectKey,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await _client.GetObjectAsync(bucket, objectKey, cancellationToken: cancellationToken);
            return true;
        }
        catch (Google.GoogleApiException ex) when (ex.Error?.Code == 404)
        {
            return false;
        }
    }

    public async Task<string> CreateSignedReadUrlAsync(
        string bucket,
        string objectKey,
        TimeSpan ttl,
        CancellationToken cancellationToken = default)
    {
        if (_emulatorHost is not null || _urlSigner is null)
        {
            var baseUri = _emulatorHost ?? "http://localhost";
            var encodedKey = Uri.EscapeDataString(objectKey);
            return $"{baseUri}/storage/v1/b/{bucket}/o/{encodedKey}?alt=media&ttl={(int)ttl.TotalSeconds}";
        }

        return await _urlSigner.SignAsync(
            bucket,
            objectKey,
            ttl,
            HttpMethod.Get,
            cancellationToken: cancellationToken);
    }
}
