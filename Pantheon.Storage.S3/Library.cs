using Amazon;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Pantheon.Storage;

namespace Pantheon.Storage.S3
{
    /// <summary>
    /// Configuration for the S3-compatible storage provider module.
    /// </summary>
    public sealed class S3StorageFluentConfiguration
    {
        private readonly List<S3BucketConfiguration> buckets = [];

        /// <summary>Gets the configured buckets in registration order.</summary>
        internal IReadOnlyList<S3BucketConfiguration> Buckets => buckets;

        /// <summary>Gets optional Amazon S3 client configuration.</summary>
        public Action<AmazonS3Config>? ClientConfiguration { get; private set; }

        /// <summary>
        /// Adds an S3 bucket provider in priority order. Omit credentials to use the
        /// default AWS credential chain.
        /// </summary>
        public S3StorageFluentConfiguration AddBucket(
            string bucketName,
            string region,
            string? serviceUrl = null,
            string? accessKeyId = null,
            string? secretAccessKey = null,
            bool forcePathStyle = false,
            string? name = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(bucketName);
            ArgumentException.ThrowIfNullOrWhiteSpace(region);
            if (serviceUrl is not null)
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(serviceUrl);
            }

            if (name is not null)
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(name);
            }

            if ((accessKeyId is null) != (secretAccessKey is null))
            {
                throw new ArgumentException("Both access key ID and secret access key must be supplied together.");
            }

            buckets.Add(new S3BucketConfiguration(
                bucketName,
                region,
                serviceUrl,
                accessKeyId,
                secretAccessKey,
                forcePathStyle,
                name));
            return this;
        }

        /// <summary>Adds Amazon S3 client configuration applied to every bucket client.</summary>
        public S3StorageFluentConfiguration ConfigureClient(Action<AmazonS3Config> configure)
        {
            ArgumentNullException.ThrowIfNull(configure);
            ClientConfiguration += configure;
            return this;
        }
    }

    internal sealed record S3BucketConfiguration(
        string BucketName,
        string Region,
        string? ServiceUrl,
        string? AccessKeyId,
        string? SecretAccessKey,
        bool ForcePathStyle,
        string? Name);

    /// <summary>
    /// Registers one or more S3 blob providers. Add <see cref="StorageModule"/> first.
    /// </summary>
    public sealed class S3StorageModule :
        IConfigurableModule<IApplication, IApplicationBuilder<IApplication>, S3StorageFluentConfiguration>
    {
        /// <inheritdoc />
        public S3StorageFluentConfiguration FluentConfiguration { get; } = new();

        /// <inheritdoc />
        public Type[] Dependencies => [typeof(StorageModule)];

        /// <inheritdoc />
        public void ConfigureBuilder(IApplicationBuilder<IApplication> builder)
        {
            ArgumentNullException.ThrowIfNull(builder);
            if (FluentConfiguration.Buckets.Count == 0)
            {
                throw new InvalidOperationException("At least one S3 bucket must be configured.");
            }

            foreach (var configuration in FluentConfiguration.Buckets)
            {
                var clientConfig = new AmazonS3Config
                {
                    RegionEndpoint = RegionEndpoint.GetBySystemName(configuration.Region),
                    ForcePathStyle = configuration.ForcePathStyle
                };
                if (configuration.ServiceUrl is not null)
                {
                    clientConfig.ServiceURL = configuration.ServiceUrl;
                }

                FluentConfiguration.ClientConfiguration?.Invoke(clientConfig);

                IAmazonS3 client = configuration.AccessKeyId is not null && configuration.SecretAccessKey is not null
                    ? new AmazonS3Client(
                        new BasicAWSCredentials(configuration.AccessKeyId, configuration.SecretAccessKey),
                        clientConfig)
                    : new AmazonS3Client(clientConfig);

                builder.Services.AddSingleton(client);
                builder.Services.AddSingleton<IStorageProvider>(services =>
                    new S3StorageProvider(
                        client,
                        configuration,
                        services.GetService<ILogger<S3StorageProvider>>()));
            }
        }

        /// <inheritdoc />
        public void ConfigureApplication(IApplication app)
        {
        }
    }

    /// <summary>
    /// Reads and writes blobs in an S3-compatible bucket.
    /// </summary>
    public sealed class S3StorageProvider : IStorageProvider
    {
        /// <summary>The provider type name.</summary>
        public const string ProviderType = "S3";

        private readonly IAmazonS3 client;
        private readonly S3BucketConfiguration configuration;
        private readonly ILogger<S3StorageProvider> logger;

        /// <inheritdoc />
        public string Name => configuration.Name ?? $"{ProviderType}:{configuration.BucketName}";

        /// <summary>Creates an S3 storage provider.</summary>
        public S3StorageProvider(
            IAmazonS3 client,
            string bucketName,
            ILogger<S3StorageProvider> logger,
            string? name = null)
            : this(
                client,
                new S3BucketConfiguration(
                    string.IsNullOrWhiteSpace(bucketName)
                        ? throw new ArgumentException("A bucket name is required.", nameof(bucketName))
                        : bucketName,
                    "us-east-1",
                    null,
                    null,
                    null,
                    false,
                    name),
                logger)
        {
        }

        internal S3StorageProvider(
            IAmazonS3 client,
            S3BucketConfiguration configuration,
            ILogger<S3StorageProvider>? logger = null)
        {
            this.client = client ?? throw new ArgumentNullException(nameof(client));
            this.configuration = configuration;
            this.logger = logger ?? NullLogger<S3StorageProvider>.Instance;
        }

        /// <inheritdoc />
        public async Task<BlobResult> PutAsync(
            string key,
            Stream content,
            BlobPutOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(content);
            var normalizedKey = StorageKeys.Normalize(key);
            cancellationToken.ThrowIfCancellationRequested();

            if (!content.CanSeek)
            {
                return new BlobResult(BlobStatus.Rejected, "S3 put requires a seekable stream");
            }

            if (options?.Overwrite == false)
            {
                var existing = await TryGetMetadataAsync(normalizedKey, cancellationToken);
                if (existing.Status == BlobStatus.Succeeded)
                {
                    return new BlobResult(BlobStatus.Rejected, "Blob already exists");
                }

                if (existing.Status is not BlobStatus.NotFound)
                {
                    return new BlobResult(existing.Status, existing.Detail);
                }
            }

            var request = new PutObjectRequest
            {
                BucketName = configuration.BucketName,
                Key = normalizedKey,
                InputStream = content,
                AutoCloseStream = false
            };
            request.Headers.ContentLength = content.Length - content.Position;
            if (options?.ContentType is not null)
            {
                request.ContentType = options.ContentType;
            }

            if (options?.Metadata is not null)
            {
                foreach (var entry in options.Metadata)
                {
                    request.Metadata[entry.Key] = entry.Value;
                }
            }

            try
            {
                await client.PutObjectAsync(request, cancellationToken);
                return new BlobResult(BlobStatus.Succeeded);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                return MapException(exception);
            }
        }

        /// <inheritdoc />
        public async Task<BlobResult<BlobContent>> TryGetAsync(
            string key,
            CancellationToken cancellationToken = default)
        {
            var normalizedKey = StorageKeys.Normalize(key);
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                var response = await client.GetObjectAsync(
                    new GetObjectRequest { BucketName = configuration.BucketName, Key = normalizedKey },
                    cancellationToken);
                return new BlobResult<BlobContent>(
                    BlobStatus.Succeeded,
                    new BlobContent(response.ResponseStream, BuildMetadata(
                        response.Headers.ContentType,
                        response.ContentLength,
                        response.ETag,
                        response.LastModified,
                        response.Metadata)));
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                return MapException<BlobContent>(exception);
            }
        }

        /// <inheritdoc />
        public Task<BlobResult<BlobMetadata>> GetMetadataAsync(
            string key,
            CancellationToken cancellationToken = default)
        {
            var normalizedKey = StorageKeys.Normalize(key);
            cancellationToken.ThrowIfCancellationRequested();
            return TryGetMetadataAsync(normalizedKey, cancellationToken);
        }

        /// <inheritdoc />
        public async Task<BlobResult> DeleteAsync(
            string key,
            CancellationToken cancellationToken = default)
        {
            var normalizedKey = StorageKeys.Normalize(key);
            cancellationToken.ThrowIfCancellationRequested();

            var existing = await TryGetMetadataAsync(normalizedKey, cancellationToken);
            if (existing.Status is not BlobStatus.Succeeded)
            {
                return new BlobResult(existing.Status, existing.Detail);
            }

            try
            {
                await client.DeleteObjectAsync(
                    new DeleteObjectRequest { BucketName = configuration.BucketName, Key = normalizedKey },
                    cancellationToken);
                return new BlobResult(BlobStatus.Succeeded);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                return MapException(exception);
            }
        }

        /// <inheritdoc />
        public async Task<BlobResult<IReadOnlyList<BlobProperties>>> ListAsync(
            string? prefix = null,
            CancellationToken cancellationToken = default)
        {
            var validPrefix = StorageKeys.ValidatePrefix(prefix);
            cancellationToken.ThrowIfCancellationRequested();

            var items = new List<BlobProperties>();
            string? continuationToken = null;
            try
            {
                do
                {
                    var response = await client.ListObjectsV2Async(
                        new ListObjectsV2Request
                        {
                            BucketName = configuration.BucketName,
                            Prefix = validPrefix,
                            ContinuationToken = continuationToken
                        },
                        cancellationToken);

                    items.AddRange(response.S3Objects.Select(obj => new BlobProperties(
                        obj.Key,
                        new BlobMetadata(
                            ContentLength: obj.Size,
                            ETag: obj.ETag,
                            LastModified: obj.LastModified.HasValue
                                ? new DateTimeOffset(obj.LastModified.Value.ToUniversalTime())
                                : null))));
                    continuationToken = response.IsTruncated == true
                        ? response.NextContinuationToken
                        : null;
                }
                while (continuationToken is not null);

                return new BlobResult<IReadOnlyList<BlobProperties>>(BlobStatus.Succeeded, items);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                return MapException<IReadOnlyList<BlobProperties>>(exception);
            }
        }

        private async Task<BlobResult<BlobMetadata>> TryGetMetadataAsync(
            string normalizedKey,
            CancellationToken cancellationToken)
        {
            try
            {
                var response = await client.GetObjectMetadataAsync(
                    new GetObjectMetadataRequest
                    {
                        BucketName = configuration.BucketName,
                        Key = normalizedKey
                    },
                    cancellationToken);
                return new BlobResult<BlobMetadata>(BlobStatus.Succeeded, BuildMetadata(
                    response.ContentType,
                    response.ContentLength,
                    response.ETag,
                    response.LastModified,
                    response.Metadata));
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                return MapException<BlobMetadata>(exception);
            }
        }

        private static BlobMetadata BuildMetadata(
            string? contentType,
            long contentLength,
            string? eTag,
            DateTime? lastModified,
            MetadataCollection? metadata)
        {
            Dictionary<string, string>? customMetadata = null;
            if (metadata is { Count: > 0 })
            {
                customMetadata = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var key in metadata.Keys)
                {
                    var name = key.StartsWith("x-amz-meta-", StringComparison.OrdinalIgnoreCase)
                        ? key["x-amz-meta-".Length..]
                        : key;
                    if (name.Length > 0)
                    {
                        customMetadata[name] = metadata[key];
                    }
                }
            }

            return new BlobMetadata(
                contentType,
                contentLength,
                eTag,
                lastModified.HasValue
                    ? new DateTimeOffset(lastModified.Value.ToUniversalTime())
                    : null,
                customMetadata);
        }

        private BlobResult MapException(Exception exception)
        {
            if (exception is AmazonServiceException serviceException && serviceException.StatusCode != 0)
            {
                return StorageHttpHelpers.MapHttpStatus(
                    serviceException.StatusCode,
                    serviceException.ErrorCode,
                    Name,
                    logger,
                    "Blob not found");
            }

            logger.LogWarning(exception, "S3 storage provider {Provider} failed", Name);
            return exception switch
            {
                OperationCanceledException => new BlobResult(BlobStatus.Unknown, "S3 operation timed out"),
                HttpRequestException or IOException =>
                    new BlobResult(BlobStatus.Unknown, "S3 network error"),
                AmazonS3Exception => new BlobResult(BlobStatus.Unknown, "S3 request failed"),
                _ => new BlobResult(BlobStatus.Unknown, "S3 storage operation failed")
            };
        }

        private BlobResult<T> MapException<T>(Exception exception)
        {
            var result = MapException(exception);
            return new BlobResult<T>(result.Status, default, result.Detail);
        }
    }
}
