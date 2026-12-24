using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Pantheon.AspNet;
using Pantheon.Storage;
using Pantheon.Storage.Composite;
using Xunit;

namespace Pantheon.Storage.Composite.Tests;

public sealed class CompositeStorageModuleTests
{
    private const string Key = "photos/a.png";

    [Fact]
    public void CompositeStorageModule_RegistersCompositeBlobStorageAsScoped()
    {
        var builder = ModularWebApplication.CreateBuilder([]);
        new StorageModule().ConfigureBuilder(builder);
        new CompositeStorageModule().ConfigureBuilder(builder);

        using var services = builder.Services.BuildServiceProvider();
        using var scope = services.CreateScope();
        var storage = scope.ServiceProvider.GetRequiredService<IBlobStorage>();
        Assert.IsType<CompositeStorageProvider>(storage);
        Assert.Same(storage, scope.ServiceProvider.GetRequiredService<IBlobStorage>());
        Assert.Same(storage, scope.ServiceProvider.GetRequiredService<CompositeStorageProvider>());
    }

    [Fact]
    public void CompositeStorageModule_DeclaresStorageModuleDependency()
    {
        Assert.Equal([typeof(StorageModule)], new CompositeStorageModule().Dependencies);
    }

    [Fact]
    public void StorageModule_DoesNotRegisterBlobStorage()
    {
        var builder = ModularWebApplication.CreateBuilder([]);
        new StorageModule().ConfigureBuilder(builder);

        using var services = builder.Services.BuildServiceProvider();

        Assert.Null(services.GetService<IBlobStorage>());
    }

    [Fact]
    public async Task CompositeStorageModule_DiscoversProvidersViaGetServices()
    {
        var first = new FakeStorageProvider { Name = "First" };
        first.EnqueueResult(new BlobResult(BlobStatus.Unavailable, "down"));
        var second = new FakeStorageProvider { Name = "Second" };
        var builder = ModularWebApplication.CreateBuilder([]);
        new StorageModule().ConfigureBuilder(builder);
        builder.Services.AddSingleton<IStorageProvider>(first);
        builder.Services.AddSingleton<IStorageProvider>(second);
        new CompositeStorageModule().ConfigureBuilder(builder);

        using var services = builder.Services.BuildServiceProvider();
        using var scope = services.CreateScope();
        var storage = scope.ServiceProvider.GetRequiredService<IBlobStorage>();
        var result = await storage.PutAsync(Key, new MemoryStream([1, 2, 3]));

        Assert.Equal(BlobStatus.Succeeded, result.Status);
        Assert.Equal(new[] { "Put:photos/a.png" }, first.Operations);
        Assert.Equal(new[] { "Put:photos/a.png" }, second.Operations);
    }

    [Fact]
    public async Task NoProviders_ReturnsUnavailable()
    {
        var storage = new CompositeStorageProvider([]);

        var put = await storage.PutAsync(Key, new MemoryStream([1, 2, 3]));
        var get = await storage.TryGetAsync(Key);
        var metadata = await storage.GetMetadataAsync(Key);
        var delete = await storage.DeleteAsync(Key);
        var list = await storage.ListAsync();

        Assert.Equal(BlobStatus.Unavailable, put.Status);
        Assert.Equal("No storage providers configured", put.Detail);
        Assert.Equal(BlobStatus.Unavailable, get.Status);
        Assert.Equal("No storage providers configured", get.Detail);
        Assert.Equal(BlobStatus.Unavailable, metadata.Status);
        Assert.Equal(BlobStatus.Unavailable, delete.Status);
        Assert.Equal(BlobStatus.Unavailable, list.Status);
    }

    [Fact]
    public async Task PutAsync_FailsOverAndRewindsSeekableStream()
    {
        var first = new FakeStorageProvider { Name = "First" };
        first.EnqueueResult(new BlobResult(BlobStatus.Unavailable, "down"));
        var second = new FakeStorageProvider { Name = "Second" };
        var storage = new CompositeStorageProvider([first, second]);
        var bytes = Encoding.UTF8.GetBytes("hello blob");
        using var content = new MemoryStream(bytes);

        var result = await storage.PutAsync(Key, content, new BlobPutOptions("text/plain"));

        Assert.Equal(BlobStatus.Succeeded, result.Status);
        Assert.Equal(bytes, second.Data[Key]);
        Assert.Equal(new[] { "Put:photos/a.png" }, first.Operations);
        Assert.Equal(new[] { "Put:photos/a.png" }, second.Operations);
        var metadata = await second.GetMetadataAsync(Key);
        Assert.Equal("text/plain", metadata.Value!.ContentType);
    }

    [Fact]
    public async Task PutAsync_WithMultipleProvidersRejectsNonSeekableStream()
    {
        var first = new FakeStorageProvider();
        var second = new FakeStorageProvider();
        var storage = new CompositeStorageProvider([first, second]);
        using var content = new NonSeekableStream(new MemoryStream([1, 2, 3]));

        var result = await storage.PutAsync(Key, content);

        Assert.Equal(BlobStatus.Rejected, result.Status);
        Assert.Contains("seekable", result.Detail, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(first.Operations);
        Assert.Empty(second.Operations);
    }

    [Fact]
    public async Task PutAsync_WithSingleProviderAllowsNonSeekableStream()
    {
        var provider = new FakeStorageProvider();
        var storage = new CompositeStorageProvider([provider]);
        using var content = new NonSeekableStream(new MemoryStream([7, 8]));

        var result = await storage.PutAsync(Key, content);

        Assert.Equal(BlobStatus.Succeeded, result.Status);
        Assert.Equal(new byte[] { 7, 8 }, provider.Data[Key]);
    }

    [Fact]
    public async Task PutAsync_StopsOnRejected()
    {
        var first = new FakeStorageProvider();
        first.EnqueueResult(new BlobResult(BlobStatus.Rejected, "bad"));
        var second = new FakeStorageProvider();
        var storage = new CompositeStorageProvider([first, second]);

        var result = await storage.PutAsync(Key, new MemoryStream([1]));

        Assert.Equal(BlobStatus.Rejected, result.Status);
        Assert.Single(first.Operations);
        Assert.Empty(second.Operations);
    }

    [Fact]
    public async Task TryGetAsync_ContinuesOnNotFoundAndDisposesIntermediateContent()
    {
        var trackingStream = new TrackingStream();
        var first = new StubStorageProvider(
            "First",
            tryGet: (_, _) => Task.FromResult(
                new BlobResult<BlobContent>(BlobStatus.Unavailable, new BlobContent(trackingStream, new BlobMetadata()))));
        var second = new FakeStorageProvider();
        await second.PutAsync(Key, new MemoryStream([42]));
        var storage = new CompositeStorageProvider([first, second]);

        var result = await storage.TryGetAsync(Key);

        Assert.Equal(BlobStatus.Succeeded, result.Status);
        Assert.True(trackingStream.IsDisposed);
        using (result.Value)
        {
            Assert.Equal(42, result.Value!.Content.ReadByte());
        }
    }

    [Fact]
    public async Task GetMetadataAndDelete_ContinueOnNotFound()
    {
        var first = new FakeStorageProvider();
        var second = new FakeStorageProvider();
        await second.PutAsync(Key, new MemoryStream([1]));
        var storage = new CompositeStorageProvider([first, second]);

        var metadata = await storage.GetMetadataAsync(Key);
        Assert.Equal(BlobStatus.Succeeded, metadata.Status);
        Assert.Equal(1, metadata.Value!.ContentLength);

        var delete = await storage.DeleteAsync(Key);
        Assert.Equal(BlobStatus.Succeeded, delete.Status);
        Assert.False(second.Data.ContainsKey(Key));
    }

    [Fact]
    public async Task ListAsync_ContinuesOnUnavailableAndStopsOnRejected()
    {
        var first = new StubStorageProvider(
            "First",
            list: (_, _) => Task.FromResult(
                new BlobResult<IReadOnlyList<BlobProperties>>(BlobStatus.Unavailable, Detail: "down")));
        var second = new FakeStorageProvider();
        await second.PutAsync("photos/b.png", new MemoryStream([1]));
        var storage = new CompositeStorageProvider([first, second]);

        var result = await storage.ListAsync("photos/");

        Assert.Equal(BlobStatus.Succeeded, result.Status);
        Assert.Single(result.Value!);
        Assert.Equal("photos/b.png", result.Value![0].Key);
    }

    [Fact]
    public async Task Operations_ThrowOnCancellation()
    {
        var storage = new CompositeStorageProvider([new FakeStorageProvider()]);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => storage.PutAsync(Key, new MemoryStream([1]), cancellationToken: cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => storage.TryGetAsync(Key, cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => storage.GetMetadataAsync(Key, cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => storage.DeleteAsync(Key, cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => storage.ListAsync(cancellationToken: cancellation.Token));
    }

    private sealed class NonSeekableStream(Stream inner) : Stream
    {
        public override bool CanRead => inner.CanRead;
        public override bool CanSeek => false;
        public override bool CanWrite => inner.CanWrite;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush() => inner.Flush();
        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => inner.Write(buffer, offset, count);
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }

    private sealed class TrackingStream : MemoryStream
    {
        public bool IsDisposed { get; private set; }

        protected override void Dispose(bool disposing)
        {
            IsDisposed = true;
            base.Dispose(disposing);
        }

        public override ValueTask DisposeAsync()
        {
            IsDisposed = true;
            return base.DisposeAsync();
        }
    }

    private sealed class StubStorageProvider(
        string name,
        Func<string, CancellationToken, Task<BlobResult<BlobContent>>>? tryGet = null,
        Func<string?, CancellationToken, Task<BlobResult<IReadOnlyList<BlobProperties>>>>? list = null) : IStorageProvider
    {
        public string Name => name;

        public Task<BlobResult> PutAsync(
            string key,
            Stream content,
            BlobPutOptions? options = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new BlobResult(BlobStatus.Succeeded));

        public Task<BlobResult<BlobContent>> TryGetAsync(
            string key,
            CancellationToken cancellationToken = default) =>
            tryGet is null
                ? Task.FromResult(new BlobResult<BlobContent>(BlobStatus.NotFound))
                : tryGet(key, cancellationToken);

        public Task<BlobResult<BlobMetadata>> GetMetadataAsync(
            string key,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new BlobResult<BlobMetadata>(BlobStatus.NotFound));

        public Task<BlobResult> DeleteAsync(
            string key,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new BlobResult(BlobStatus.NotFound));

        public Task<BlobResult<IReadOnlyList<BlobProperties>>> ListAsync(
            string? prefix = null,
            CancellationToken cancellationToken = default) =>
            list is null
                ? Task.FromResult(new BlobResult<IReadOnlyList<BlobProperties>>(
                    BlobStatus.Succeeded,
                    Array.Empty<BlobProperties>()))
                : list(prefix, cancellationToken);
    }
}
