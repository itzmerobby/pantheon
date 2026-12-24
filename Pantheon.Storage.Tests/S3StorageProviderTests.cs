using System.Net;
using System.Text;
using Amazon;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Pantheon.AspNet;
using Pantheon.Storage;
using Pantheon.Storage.S3;
using Xunit;

namespace Pantheon.Storage.Tests;

public sealed class S3StorageProviderTests
{
    private const string Bucket = "uploads";
    private const string Key = "photos/a.png";

    [Fact]
    public void S3StorageModule_RequiresBucketAndDependsOnStorageModule()
    {
        var builder = ModularWebApplication.CreateBuilder([]);
        var module = new S3StorageModule();
        Assert.Equal([typeof(StorageModule)], module.Dependencies);
        Assert.Throws<InvalidOperationException>(() => module.ConfigureBuilder(builder));

        module.FluentConfiguration.AddBucket(
            Bucket,
            "us-east-1",
            accessKeyId: "key",
            secretAccessKey: "secret");
        new StorageModule().ConfigureBuilder(builder);
        module.ConfigureBuilder(builder);

        using var services = builder.Services.BuildServiceProvider();
        Assert.Single(services.GetServices<IStorageProvider>());
    }

    [Fact]
    public async Task PutAsync_SetsContentLengthContentTypeAndMetadataWithoutDisposingStream()
    {
        var client = new Mock<IAmazonS3>();
        PutObjectRequest? captured = null;
        client.Setup(c => c.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()))
            .Callback<PutObjectRequest, CancellationToken>((request, _) => captured = request)
            .ReturnsAsync(new PutObjectResponse());
        var provider = new S3StorageProvider(
            client.Object,
            Bucket,
            NullLogger<S3StorageProvider>.Instance,
            name: "Primary");
        var bytes = Encoding.UTF8.GetBytes("s3 body");
        using var content = new MemoryStream(bytes);

        var result = await provider.PutAsync(
            Key,
            content,
            new BlobPutOptions("image/png", new Dictionary<string, string> { ["owner"] = "team-a" }));

        Assert.Equal(BlobStatus.Succeeded, result.Status);
        Assert.Equal("Primary", provider.Name);
        Assert.NotNull(captured);
        Assert.Equal(Bucket, captured!.BucketName);
        Assert.Equal(Key, captured.Key);
        Assert.Equal(bytes.Length, captured.Headers.ContentLength);
        Assert.Equal("image/png", captured.ContentType);
        Assert.Equal("team-a", captured.Metadata["owner"]);
        Assert.False(captured.AutoCloseStream);
        Assert.True(content.CanRead);
    }

    [Fact]
    public async Task PutAsync_WithOverwriteFalseChecksExistenceAndRejectsExistingBlob()
    {
        var client = new Mock<IAmazonS3>();
        client.Setup(c => c.GetObjectMetadataAsync(
                It.Is<GetObjectMetadataRequest>(request => request.Key == Key),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GetObjectMetadataResponse { ContentLength = 3 });
        var provider = new S3StorageProvider(client.Object, Bucket, NullLogger<S3StorageProvider>.Instance);

        var result = await provider.PutAsync(
            Key,
            new MemoryStream([1]),
            new BlobPutOptions(Overwrite: false));

        Assert.Equal(BlobStatus.Rejected, result.Status);
        client.Verify(
            c => c.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task PutAsync_RejectsNonSeekableStream()
    {
        var client = new Mock<IAmazonS3>();
        var provider = new S3StorageProvider(client.Object, Bucket, NullLogger<S3StorageProvider>.Instance);

        var result = await provider.PutAsync(Key, new NonSeekableStream(new MemoryStream([1])));

        Assert.Equal(BlobStatus.Rejected, result.Status);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, BlobStatus.NotFound)]
    [InlineData(HttpStatusCode.Forbidden, BlobStatus.Unavailable)]
    [InlineData(HttpStatusCode.TooManyRequests, BlobStatus.Unavailable)]
    [InlineData(HttpStatusCode.BadRequest, BlobStatus.Rejected)]
    [InlineData(HttpStatusCode.InternalServerError, BlobStatus.Unknown)]
    public async Task Operations_MapAmazonS3Exceptions(HttpStatusCode status, BlobStatus expected)
    {
        var client = new Mock<IAmazonS3>();
        var exception = new AmazonS3Exception("failure") { StatusCode = status, ErrorCode = "SomeCode" };
        client.Setup(c => c.GetObjectAsync(It.IsAny<GetObjectRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(exception);
        client.Setup(c => c.ListObjectsV2Async(It.IsAny<ListObjectsV2Request>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(exception);
        var provider = new S3StorageProvider(client.Object, Bucket, NullLogger<S3StorageProvider>.Instance);

        var get = await provider.TryGetAsync(Key);
        var list = await provider.ListAsync();

        Assert.Equal(expected, get.Status);
        Assert.Equal(expected, list.Status);
    }

    [Fact]
    public async Task TryGetAsync_ReturnsStreamAndMetadata()
    {
        var client = new Mock<IAmazonS3>();
        var response = new GetObjectResponse
        {
            ResponseStream = new MemoryStream([9, 8]),
            ContentLength = 2,
            ETag = "\"etag\"",
            LastModified = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc)
        };
        response.Headers.ContentType = "image/png";
        response.Metadata.Add("owner", "team-a");
        client.Setup(c => c.GetObjectAsync(It.IsAny<GetObjectRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(response);
        var provider = new S3StorageProvider(client.Object, Bucket, NullLogger<S3StorageProvider>.Instance);

        var result = await provider.TryGetAsync(Key);

        Assert.Equal(BlobStatus.Succeeded, result.Status);
        Assert.NotNull(result.Value);
        using (result.Value)
        {
            Assert.Equal("image/png", result.Value!.Metadata.ContentType);
            Assert.Equal(2, result.Value.Metadata.ContentLength);
            Assert.Equal("\"etag\"", result.Value.Metadata.ETag);
            Assert.Equal("team-a", result.Value.Metadata.Metadata!["owner"]);
            Assert.Equal(new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero), result.Value.Metadata.LastModified);
            Assert.Equal(9, result.Value.Content.ReadByte());
        }
    }

    [Fact]
    public async Task DeleteAsync_ReturnsNotFoundWhenObjectDoesNotExist()
    {
        var client = new Mock<IAmazonS3>();
        client.Setup(c => c.GetObjectMetadataAsync(It.IsAny<GetObjectMetadataRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AmazonS3Exception("missing") { StatusCode = HttpStatusCode.NotFound });
        var provider = new S3StorageProvider(client.Object, Bucket, NullLogger<S3StorageProvider>.Instance);

        var result = await provider.DeleteAsync(Key);

        Assert.Equal(BlobStatus.NotFound, result.Status);
        client.Verify(
            c => c.DeleteObjectAsync(It.IsAny<DeleteObjectRequest>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task DeleteAsync_DeletesExistingObject()
    {
        var client = new Mock<IAmazonS3>();
        client.Setup(c => c.GetObjectMetadataAsync(It.IsAny<GetObjectMetadataRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GetObjectMetadataResponse());
        client.Setup(c => c.DeleteObjectAsync(It.IsAny<DeleteObjectRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DeleteObjectResponse());
        var provider = new S3StorageProvider(client.Object, Bucket, NullLogger<S3StorageProvider>.Instance);

        var result = await provider.DeleteAsync(Key);

        Assert.Equal(BlobStatus.Succeeded, result.Status);
    }

    [Fact]
    public async Task ListAsync_FollowsPagination()
    {
        var client = new Mock<IAmazonS3>();
        client.SetupSequence(c => c.ListObjectsV2Async(It.IsAny<ListObjectsV2Request>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ListObjectsV2Response
            {
                IsTruncated = true,
                NextContinuationToken = "next",
                S3Objects = [new S3Object { Key = "photos/1.png", Size = 10 }]
            })
            .ReturnsAsync(new ListObjectsV2Response
            {
                IsTruncated = false,
                S3Objects = [new S3Object { Key = "photos/2.png", Size = 20 }]
            });
        var provider = new S3StorageProvider(client.Object, Bucket, NullLogger<S3StorageProvider>.Instance);

        var result = await provider.ListAsync("photos/");

        Assert.Equal(BlobStatus.Succeeded, result.Status);
        Assert.Equal(new[] { "photos/1.png", "photos/2.png" }, result.Value!.Select(item => item.Key));
        client.Verify(
            c => c.ListObjectsV2Async(
                It.Is<ListObjectsV2Request>(request => request.ContinuationToken == "next"),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task Operations_RethrowCallerCancellation()
    {
        var client = new Mock<IAmazonS3>();
        client.Setup(c => c.PutObjectAsync(It.IsAny<PutObjectRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException());
        var provider = new S3StorageProvider(client.Object, Bucket, NullLogger<S3StorageProvider>.Instance);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => provider.PutAsync(Key, new MemoryStream([1]), cancellationToken: cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => provider.TryGetAsync(Key, cancellation.Token));
    }

    [Fact]
    public async Task PutAsync_WithRealAmazonS3ClientSendsContentLengthAndBody()
    {
        using var handler = new CapturingHttpMessageHandler();
        var config = new AmazonS3Config
        {
            RegionEndpoint = RegionEndpoint.USEast1,
            ForcePathStyle = true,
            ServiceURL = "http://localhost:9000",
            HttpClientFactory = new StubHttpClientFactory(handler.Client)
        };
        using var client = new AmazonS3Client(new BasicAWSCredentials("key", "secret"), config);
        var provider = new S3StorageProvider(client, Bucket, NullLogger<S3StorageProvider>.Instance);
        var bytes = Encoding.UTF8.GetBytes("body bytes");
        using var content = new MemoryStream(bytes);

        var result = await provider.PutAsync(Key, content, new BlobPutOptions("text/plain"));

        Assert.Equal(BlobStatus.Succeeded, result.Status);
        Assert.NotNull(handler.Request);
        Assert.Equal(HttpMethod.Put, handler.Request!.Method);
        Assert.Contains(bytes, handler.Body);
        long? decodedLength = null;
        if (handler.Request.Headers.TryGetValues("x-amz-decoded-content-length", out var values)
            && long.TryParse(values.FirstOrDefault(), out var parsedLength))
        {
            decodedLength = parsedLength;
        }

        Assert.Equal(bytes.Length, decodedLength ?? handler.Request.Content?.Headers.ContentLength);
        Assert.Equal("text/plain", handler.Request.Content?.Headers.ContentType?.MediaType);
    }

    private sealed class StubHttpClientFactory(HttpClient client) : HttpClientFactory
    {
        public override HttpClient CreateHttpClient(IClientConfig clientConfig) => client;
    }

    private sealed class CapturingHttpMessageHandler : HttpMessageHandler
    {
        private readonly HttpClient client;

        public CapturingHttpMessageHandler()
        {
            client = new HttpClient(this, disposeHandler: false);
        }

        public HttpClient Client => client;
        public HttpRequestMessage? Request { get; private set; }
        public byte[] Body { get; private set; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Request = request;
            Body = request.Content is null
                ? []
                : await request.Content.ReadAsByteArrayAsync(cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                client.Dispose();
            }

            base.Dispose(disposing);
        }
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
