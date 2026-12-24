using System.Net;
using System.Reflection;
using System.Text;
using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Pantheon.AspNet;
using Pantheon.Storage;
using Pantheon.Storage.AzureBlob;
using Xunit;
using AzureBlobContentInfo = Azure.Storage.Blobs.Models.BlobContentInfo;
using AzureBlobDownloadDetails = Azure.Storage.Blobs.Models.BlobDownloadDetails;
using AzureBlobDownloadStreamingResult = Azure.Storage.Blobs.Models.BlobDownloadStreamingResult;
using AzureBlobItem = Azure.Storage.Blobs.Models.BlobItem;
using AzureBlobItemProperties = Azure.Storage.Blobs.Models.BlobItemProperties;
using AzureBlobProperties = Azure.Storage.Blobs.Models.BlobProperties;

namespace Pantheon.Storage.Tests;

public sealed class AzureBlobStorageProviderTests
{
    private const string Container = "uploads";
    private const string Key = "photos/a.png";

    [Fact]
    public void AzureBlobStorageModule_RequiresContainerAndDependsOnStorageModule()
    {
        var builder = ModularWebApplication.CreateBuilder([]);
        var module = new AzureBlobStorageModule();
        Assert.Equal([typeof(StorageModule)], module.Dependencies);
        Assert.Throws<InvalidOperationException>(() => module.ConfigureBuilder(builder));

        module.FluentConfiguration.AddContainer("UseDevelopmentStorage=true", Container);
        new StorageModule().ConfigureBuilder(builder);
        module.ConfigureBuilder(builder);

        using var services = builder.Services.BuildServiceProvider();
        Assert.Single(services.GetServices<IStorageProvider>());
    }

    [Fact]
    public async Task PutAsync_UploadsWithContentTypeMetadataAndSingleConcurrency()
    {
        var container = new Mock<BlobContainerClient>();
        var blob = new Mock<BlobClient>();
        BlobUploadOptions? captured = null;
        container.Setup(c => c.GetBlobClient(Key)).Returns(blob.Object);
        blob.Setup(b => b.UploadAsync(
                It.IsAny<Stream>(),
                It.IsAny<BlobUploadOptions>(),
                It.IsAny<CancellationToken>()))
            .Callback<Stream, BlobUploadOptions, CancellationToken>((_, options, _) => captured = options)
            .ReturnsAsync(Response.FromValue(CreateContentInfo(), Mock.Of<Response>()));
        var provider = new AzureBlobStorageProvider(container.Object, Container, name: "Primary");
        using var content = new MemoryStream(Encoding.UTF8.GetBytes("azure body"));

        var result = await provider.PutAsync(
            Key,
            content,
            new BlobPutOptions("image/png", new Dictionary<string, string> { ["owner"] = "team-a" }));

        Assert.Equal(BlobStatus.Succeeded, result.Status);
        Assert.Equal("Primary", provider.Name);
        Assert.NotNull(captured);
        Assert.Equal("image/png", captured!.HttpHeaders.ContentType);
        Assert.Equal("team-a", captured.Metadata!["owner"]);
        Assert.Equal(1, captured.TransferOptions.MaximumConcurrency);
        Assert.Null(captured.Conditions);
        Assert.True(content.CanRead);
    }

    [Fact]
    public async Task PutAsync_WithOverwriteFalseChecksExistenceAndSetsPrecondition()
    {
        var container = new Mock<BlobContainerClient>();
        var blob = new Mock<BlobClient>();
        BlobUploadOptions? captured = null;
        container.Setup(c => c.GetBlobClient(Key)).Returns(blob.Object);
        blob.Setup(b => b.ExistsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Response.FromValue(false, Mock.Of<Response>()));
        blob.Setup(b => b.UploadAsync(
                It.IsAny<Stream>(),
                It.IsAny<BlobUploadOptions>(),
                It.IsAny<CancellationToken>()))
            .Callback<Stream, BlobUploadOptions, CancellationToken>((_, options, _) => captured = options)
            .ReturnsAsync(Response.FromValue(CreateContentInfo(), Mock.Of<Response>()));
        var provider = new AzureBlobStorageProvider(container.Object, Container);

        var result = await provider.PutAsync(Key, new MemoryStream([1]), new BlobPutOptions(Overwrite: false));

        Assert.Equal(BlobStatus.Succeeded, result.Status);
        Assert.Equal(ETag.All, captured!.Conditions!.IfNoneMatch);
    }

    [Fact]
    public async Task PutAsync_WithOverwriteFalseRejectsExistingBlob()
    {
        var container = new Mock<BlobContainerClient>();
        var blob = new Mock<BlobClient>();
        container.Setup(c => c.GetBlobClient(Key)).Returns(blob.Object);
        blob.Setup(b => b.ExistsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(Response.FromValue(true, Mock.Of<Response>()));
        var provider = new AzureBlobStorageProvider(container.Object, Container);

        var result = await provider.PutAsync(Key, new MemoryStream([1]), new BlobPutOptions(Overwrite: false));

        Assert.Equal(BlobStatus.Rejected, result.Status);
        blob.Verify(
            b => b.UploadAsync(It.IsAny<Stream>(), It.IsAny<BlobUploadOptions>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task PutAsync_RejectsNonSeekableStream()
    {
        var container = new Mock<BlobContainerClient>();
        var provider = new AzureBlobStorageProvider(container.Object, Container);

        var result = await provider.PutAsync(Key, new NonSeekableStream(new MemoryStream([1])));

        Assert.Equal(BlobStatus.Rejected, result.Status);
    }

    [Fact]
    public async Task TryGetAndGetMetadata_ReturnStreamAndMetadata()
    {
        var container = new Mock<BlobContainerClient>();
        var blob = new Mock<BlobClient>();
        var lastModified = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        var customMetadata = new Dictionary<string, string> { ["owner"] = "team-a" };
        var downloadDetails = CreateModel<AzureBlobDownloadDetails>("BlobDownloadDetails",
            ("contentLength", 2L),
            ("contentType", "image/png"),
            ("eTag", new ETag("\"etag\"")),
            ("lastModified", lastModified),
            ("metadata", (IDictionary<string, string>)customMetadata));
        var downloadResult = CreateModel<AzureBlobDownloadStreamingResult>(
            "BlobDownloadStreamingResult",
            ("content", (Stream)new MemoryStream([5, 6])),
            ("details", downloadDetails));
        var properties = CreateModel<AzureBlobProperties>("BlobProperties",
            ("contentLength", 2L),
            ("contentType", "image/png"),
            ("eTag", new ETag("\"etag\"")),
            ("lastModified", lastModified),
            ("metadata", (IDictionary<string, string>)customMetadata));

        container.Setup(c => c.GetBlobClient(Key)).Returns(blob.Object);
        blob.Setup(b => b.DownloadStreamingAsync(
                It.IsAny<BlobDownloadOptions>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Response.FromValue(downloadResult, Mock.Of<Response>()));
        blob.Setup(b => b.GetPropertiesAsync(It.IsAny<BlobRequestConditions>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Response.FromValue(properties, Mock.Of<Response>()));
        var provider = new AzureBlobStorageProvider(container.Object, Container);

        var get = await provider.TryGetAsync(Key);
        Assert.Equal(BlobStatus.Succeeded, get.Status);
        using (get.Value)
        {
            Assert.Equal("image/png", get.Value!.Metadata.ContentType);
            Assert.Equal(2, get.Value.Metadata.ContentLength);
            Assert.Equal("\"etag\"", get.Value.Metadata.ETag);
            Assert.Equal("team-a", get.Value.Metadata.Metadata!["owner"]);
            Assert.Equal(lastModified, get.Value.Metadata.LastModified);
            Assert.Equal(5, get.Value.Content.ReadByte());
        }

        var metadata = await provider.GetMetadataAsync(Key);
        Assert.Equal(BlobStatus.Succeeded, metadata.Status);
        Assert.Equal("image/png", metadata.Value!.ContentType);
        Assert.Equal("team-a", metadata.Value.Metadata!["owner"]);
    }

    [Fact]
    public async Task DeleteAsync_MapsDeleteIfExistsResult()
    {
        var container = new Mock<BlobContainerClient>();
        var blob = new Mock<BlobClient>();
        container.Setup(c => c.GetBlobClient(Key)).Returns(blob.Object);
        blob.SetupSequence(b => b.DeleteIfExistsAsync(
                It.IsAny<DeleteSnapshotsOption>(),
                It.IsAny<BlobRequestConditions>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Response.FromValue(true, Mock.Of<Response>()))
            .ReturnsAsync(Response.FromValue(false, Mock.Of<Response>()));
        var provider = new AzureBlobStorageProvider(container.Object, Container);

        Assert.Equal(BlobStatus.Succeeded, (await provider.DeleteAsync(Key)).Status);
        Assert.Equal(BlobStatus.NotFound, (await provider.DeleteAsync(Key)).Status);
    }

    [Fact]
    public async Task ListAsync_ReturnsBlobsWithPrefix()
    {
        var container = new Mock<BlobContainerClient>();
        var itemProperties = CreateModel<AzureBlobItemProperties>("BlobItemProperties", ("contentLength", 7L));
        var item = CreateModel<AzureBlobItem>("BlobItem",
            ("name", "photos/1.png"),
            ("properties", itemProperties),
            ("metadata", (IDictionary<string, string>?)null));
        var page = Page<AzureBlobItem>.FromValues([item], null, Mock.Of<Response>());
        container.Setup(c => c.GetBlobsAsync(
                BlobTraits.None,
                BlobStates.None,
                "photos/",
                It.IsAny<CancellationToken>()))
            .Returns(AsyncPageable<AzureBlobItem>.FromPages([page]));
        var provider = new AzureBlobStorageProvider(container.Object, Container);

        var result = await provider.ListAsync("photos/");

        Assert.Equal(BlobStatus.Succeeded, result.Status);
        Assert.Single(result.Value!);
        Assert.Equal("photos/1.png", result.Value![0].Key);
        Assert.Equal(7, result.Value[0].Metadata.ContentLength);
    }

    [Theory]
    [InlineData(404, null, BlobStatus.NotFound)]
    [InlineData(403, "AuthorizationFailure", BlobStatus.Unavailable)]
    [InlineData(409, "LeaseIdMissing", BlobStatus.Unavailable)]
    [InlineData(409, "BlobAlreadyExists", BlobStatus.Rejected)]
    [InlineData(400, "InvalidHeaderValue", BlobStatus.Rejected)]
    [InlineData(500, null, BlobStatus.Unknown)]
    public async Task Operations_MapRequestFailedExceptions(int status, string? errorCode, BlobStatus expected)
    {
        var container = new Mock<BlobContainerClient>();
        var blob = new Mock<BlobClient>();
        container.Setup(c => c.GetBlobClient(Key)).Returns(blob.Object);
        blob.Setup(b => b.GetPropertiesAsync(It.IsAny<BlobRequestConditions>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new RequestFailedException(status, "failure", errorCode, null));
        var provider = new AzureBlobStorageProvider(container.Object, Container);

        var result = await provider.GetMetadataAsync(Key);

        Assert.Equal(expected, result.Status);
    }

    [Fact]
    public async Task Operations_RethrowCallerCancellation()
    {
        var container = new Mock<BlobContainerClient>();
        var provider = new AzureBlobStorageProvider(container.Object, Container);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => provider.PutAsync(Key, new MemoryStream([1]), cancellationToken: cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => provider.TryGetAsync(Key, cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => provider.GetMetadataAsync(Key, cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => provider.DeleteAsync(Key, cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => provider.ListAsync(cancellationToken: cancellation.Token));
    }

    private static AzureBlobContentInfo CreateContentInfo() =>
        CreateModel<AzureBlobContentInfo>("BlobContentInfo");

    private static T CreateModel<T>(string factoryName, params (string Name, object? Value)[] values)
    {
        var matchingFactories = typeof(BlobsModelFactory)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Where(method => method.Name == factoryName
                && values.All(value => method.GetParameters().Any(parameter => parameter.Name == value.Name)))
            .OrderBy(method => method.GetParameters().Length);
        var factory = matchingFactories.First();
        var arguments = factory.GetParameters().Select(parameter =>
        {
            var value = values.FirstOrDefault(entry => entry.Name == parameter.Name).Value;
            return value ?? (parameter.ParameterType.IsValueType
                ? Activator.CreateInstance(parameter.ParameterType)
                : null);
        }).ToArray();
        return (T)factory.Invoke(null, arguments)!;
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
    }
}
