using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Pantheon.AspNet;
using Pantheon.Storage;
using Pantheon.Storage.Local;
using Xunit;

namespace Pantheon.Storage.Tests;

public sealed class LocalStorageProviderTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "pantheon-storage-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(root))
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void LocalStorageModule_RequiresRootDirectoryAndDependsOnStorageModule()
    {
        var builder = ModularWebApplication.CreateBuilder([]);
        var module = new LocalStorageModule();
        Assert.Equal([typeof(StorageModule)], module.Dependencies);
        Assert.Throws<InvalidOperationException>(() => module.ConfigureBuilder(builder));

        module.FluentConfiguration.UseRootDirectory(root);
        new StorageModule().ConfigureBuilder(builder);
        module.ConfigureBuilder(builder);

        using var services = builder.Services.BuildServiceProvider();
        Assert.Single(services.GetServices<IStorageProvider>());
        Assert.True(Directory.Exists(root));
    }

    [Fact]
    public async Task PutTryGetMetadataAndDelete_RoundTripBytesAndMetadata()
    {
        var provider = new LocalStorageProvider(root);
        var bytes = Encoding.UTF8.GetBytes("local blob content");
        var metadata = new Dictionary<string, string> { ["owner"] = "team-a" };
        using var content = new MemoryStream(bytes);

        var put = await provider.PutAsync(
            "nested/photos/a.png",
            content,
            new BlobPutOptions("image/png", metadata));

        Assert.Equal(BlobStatus.Succeeded, put.Status);
        Assert.Equal("Local", provider.Name);
        Assert.True(File.Exists(Path.Combine(root, "nested", "photos", "a.png")));

        var metadataResult = await provider.GetMetadataAsync("nested/photos/a.png");
        Assert.Equal(BlobStatus.Succeeded, metadataResult.Status);
        Assert.Equal("image/png", metadataResult.Value!.ContentType);
        Assert.Equal(bytes.Length, metadataResult.Value.ContentLength);
        Assert.Equal("team-a", metadataResult.Value.Metadata!["owner"]);
        Assert.NotNull(metadataResult.Value.ETag);
        Assert.NotNull(metadataResult.Value.LastModified);

        var get = await provider.TryGetAsync("nested/photos/a.png");
        Assert.Equal(BlobStatus.Succeeded, get.Status);
        using (get.Value)
        {
            using var buffer = new MemoryStream();
            await get.Value!.Content.CopyToAsync(buffer);
            Assert.Equal(bytes, buffer.ToArray());
        }

        var list = await provider.ListAsync("nested/photos/");
        Assert.Equal(BlobStatus.Succeeded, list.Status);
        Assert.Single(list.Value!);
        Assert.Equal("nested/photos/a.png", list.Value![0].Key);

        var delete = await provider.DeleteAsync("nested/photos/a.png");
        Assert.Equal(BlobStatus.Succeeded, delete.Status);
        Assert.Equal(BlobStatus.NotFound, (await provider.TryGetAsync("nested/photos/a.png")).Status);
        Assert.Equal(BlobStatus.NotFound, (await provider.DeleteAsync("nested/photos/a.png")).Status);
    }

    [Fact]
    public async Task PutAsync_RespectsOverwriteFalse()
    {
        var provider = new LocalStorageProvider(root);
        await provider.PutAsync("file.txt", new MemoryStream([1]));

        var rejected = await provider.PutAsync(
            "file.txt",
            new MemoryStream([2]),
            new BlobPutOptions(Overwrite: false));

        Assert.Equal(BlobStatus.Rejected, rejected.Status);
        Assert.Equal(new byte[] { 1 }, await File.ReadAllBytesAsync(Path.Combine(root, "file.txt")));
    }

    [Fact]
    public async Task PutAsync_ReplacesExistingBlobAndClearsStaleSidecar()
    {
        var provider = new LocalStorageProvider(root);
        await provider.PutAsync(
            "file.txt",
            new MemoryStream([1]),
            new BlobPutOptions("text/plain", new Dictionary<string, string> { ["a"] = "b" }));
        await provider.PutAsync("file.txt", new MemoryStream([2, 3]));

        var metadata = await provider.GetMetadataAsync("file.txt");
        Assert.Equal(BlobStatus.Succeeded, metadata.Status);
        Assert.Null(metadata.Value!.ContentType);
        Assert.Null(metadata.Value.Metadata);
        Assert.Equal(2, metadata.Value.ContentLength);
    }

    [Fact]
    public async Task ListAsync_ExcludesMetadataDirectoryAndTemporaryFiles()
    {
        var provider = new LocalStorageProvider(root);
        await provider.PutAsync("a/1.txt", new MemoryStream([1]), new BlobPutOptions("text/plain"));
        await provider.PutAsync("b/2.txt", new MemoryStream([2]));
        Directory.CreateDirectory(Path.Combine(root, ".pantheon-metadata"));
        await File.WriteAllTextAsync(Path.Combine(root, ".pantheon-metadata", "extra.json"), "{}");
        await File.WriteAllTextAsync(Path.Combine(root, "orphan.tmp"), "temp");

        var all = await provider.ListAsync();
        Assert.Equal(BlobStatus.Succeeded, all.Status);
        Assert.Equal(new[] { "a/1.txt", "b/2.txt" }, all.Value!.Select(item => item.Key));

        var prefix = await provider.ListAsync("a/");
        Assert.Equal(new[] { "a/1.txt" }, prefix.Value!.Select(item => item.Key));

        var partialPrefix = await provider.ListAsync("a");
        Assert.Equal(new[] { "a/1.txt" }, partialPrefix.Value!.Select(item => item.Key));
    }

    [Theory]
    [InlineData("../outside.txt")]
    [InlineData("a/../../outside.txt")]
    [InlineData("a\\b.txt")]
    [InlineData(".pantheon-metadata/secret.json")]
    [InlineData("bad:file.txt")]
    public async Task PutAsync_RejectsUnsafeKeys(string key)
    {
        var provider = new LocalStorageProvider(root);

        var result = await provider.PutAsync(key, new MemoryStream([1]));

        Assert.Equal(BlobStatus.Rejected, result.Status);
        Assert.False(Directory.Exists(root) && Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).Any());
    }

    [Fact]
    public async Task Operations_ThrowOnCancellation()
    {
        var provider = new LocalStorageProvider(root);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => provider.PutAsync("a.txt", new MemoryStream([1]), cancellationToken: cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => provider.TryGetAsync("a.txt", cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => provider.GetMetadataAsync("a.txt", cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => provider.DeleteAsync("a.txt", cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => provider.ListAsync(cancellationToken: cancellation.Token));
    }
}
