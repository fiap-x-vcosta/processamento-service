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
    private readonly bool _emulator;

    public GcsObjectStorage(IOptions<StorageOptions> options)
    {
        var emulatorHost = options.Value.EmulatorHost;
        _emulator = !string.IsNullOrWhiteSpace(emulatorHost);
        if (_emulator)
        {
            var builder = new StorageClientBuilder
            {
                UnauthenticatedAccess = true,
                BaseUri = emulatorHost!.TrimEnd('/') + "/storage/v1/"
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
        if (_emulator || _urlSigner is null)
        {
            return $"http://localhost/{bucket}/{objectKey}?ttl={(int)ttl.TotalSeconds}";
        }

        return await _urlSigner.SignAsync(
            bucket,
            objectKey,
            ttl,
            HttpMethod.Get,
            cancellationToken: cancellationToken);
    }
}
