using System.Collections.Concurrent;
using Application.Abstractions.Storage;

namespace Infrastructure.Storage;

public sealed class InMemoryObjectStorage : IObjectStorage
{
    private readonly ConcurrentDictionary<string, byte[]> _objects = new(StringComparer.Ordinal);

    public Task UploadAsync(
        string bucket,
        string objectKey,
        Stream content,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        using var ms = new MemoryStream();
        content.CopyTo(ms);
        _objects[Key(bucket, objectKey)] = ms.ToArray();
        return Task.CompletedTask;
    }

    public Task<Stream> OpenReadAsync(
        string bucket,
        string objectKey,
        CancellationToken cancellationToken = default)
    {
        if (!_objects.TryGetValue(Key(bucket, objectKey), out var bytes))
        {
            throw new FileNotFoundException($"Object not found: {bucket}/{objectKey}");
        }

        return Task.FromResult<Stream>(new MemoryStream(bytes, writable: false));
    }

    public Task DeleteAsync(
        string bucket,
        string objectKey,
        CancellationToken cancellationToken = default)
    {
        _objects.TryRemove(Key(bucket, objectKey), out _);
        return Task.CompletedTask;
    }

    public Task<bool> ExistsAsync(
        string bucket,
        string objectKey,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(_objects.ContainsKey(Key(bucket, objectKey)));

    public Task<string> CreateSignedReadUrlAsync(
        string bucket,
        string objectKey,
        TimeSpan ttl,
        CancellationToken cancellationToken = default) =>
        Task.FromResult($"memory://{bucket}/{objectKey}?ttl={ttl.TotalSeconds}");

    private static string Key(string bucket, string objectKey) => $"{bucket}/{objectKey}";
}
