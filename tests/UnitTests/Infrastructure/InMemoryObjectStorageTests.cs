using Infrastructure.Storage;

namespace UnitTests.Infrastructure;

public sealed class InMemoryObjectStorageTests
{
    [Fact]
    public async Task Upload_Exists_Read_Delete_SignedUrl()
    {
        var storage = new InMemoryObjectStorage();
        await using var stream = new MemoryStream([1, 2, 3]);
        await storage.UploadAsync("bucket", "key", stream, "application/octet-stream");

        Assert.True(await storage.ExistsAsync("bucket", "key"));
        await using var read = await storage.OpenReadAsync("bucket", "key");
        Assert.Equal(3, read.Length);

        var url = await storage.CreateSignedReadUrlAsync("bucket", "key", TimeSpan.FromHours(1));
        Assert.Contains("memory://bucket/key", url, StringComparison.Ordinal);

        await storage.DeleteAsync("bucket", "key");
        Assert.False(await storage.ExistsAsync("bucket", "key"));
    }

    [Fact]
    public async Task OpenRead_Ausente_Lanca()
    {
        var storage = new InMemoryObjectStorage();
        await Assert.ThrowsAsync<FileNotFoundException>(() =>
            storage.OpenReadAsync("bucket", "missing"));
    }
}
