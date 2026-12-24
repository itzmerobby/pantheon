using System.Net;
using Azure;
using Azure.Core;
using Azure.Storage;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Pantheon.Storage;

namespace Pantheon.Storage.AzureBlob
{
    /// <summary>
    /// Configuration for the Azure Blob Storage provider module.
    /// </summary>
    public sealed class AzureBlobStorageFluentConfiguration
    {
        private readonly List<AzureBlobContainerRegistration> containers = [];

        /// <summary>Gets the configured containers in registration order.</summary>
        internal IReadOnlyList<AzureBlobContainerRegistration> Containers => containers;

        /// <summary>Gets optional blob client options configuration.</summary>
        public Action<BlobClientOptions>? ClientOptionsConfiguration { get; private set; }

        /// <summary>Adds a container using an Azure Storage connection string.</summary>
        public AzureBlobStorageFluentConfiguration AddContainer(
            string connectionString,
            string containerName,
            string? name = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
            ArgumentException.ThrowIfNullOrWhiteSpace(containerName);
            if (name is not null)
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(name);
            }

            containers.Add(new AzureBlobContainerRegistration(
                connectionString,
                null,
                null,
                containerName,
                name));
            return this;
        }

        /// <summary>Adds a container using a service URI and an Azure SDK token credential.</summary>
        public AzureBlobStorageFluentConfiguration AddContainer(
            Uri serviceUri,
            TokenCredential credential,
            string containerName,
            string? name = null)
        {
            ArgumentNullException.ThrowIfNull(serviceUri);
            ArgumentNullException.ThrowIfNull(credential);
            ArgumentException.ThrowIfNullOrWhiteSpace(containerName);
            if (name is not null)
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(name);
            }

            containers.Add(new AzureBlobContainerRegistration(
                null,
                serviceUri,
                credential,
                containerName,
                name));
            return this;
        }

        /// <summary>Adds blob client options configuration applied to all service clients.</summary>
        public AzureBlobStorageFluentConfiguration ConfigureClientOptions(Action<BlobClientOptions> configure)
        {
            ArgumentNullException.ThrowIfNull(configure);
            ClientOptionsConfiguration += configure;
            return this;
        }
    }

    internal sealed record AzureBlobContainerRegistration(
        string? ConnectionString,
        Uri? ServiceUri,
        TokenCredential? Credential,
        string ContainerName,
        string? Name);

    /// <summary>
    /// Registers one or more Azure Blob Storage providers. Add <see cref="StorageModule"/> first.
    /// </summary>
    public sealed class AzureBlobStorageModule :
        IConfigurableModule<
            IApplication,
            IApplicationBuilder<IApplication>,
            AzureBlobStorageFluentConfiguration>
    {
        /// <inheritdoc />
        public AzureBlobStorageFluentConfiguration FluentConfiguration { get; } = new();

        /// <inheritdoc />
        public Type[] Dependencies => [typeof(StorageModule)];

        /// <inheritdoc />
        public void ConfigureBuilder(IApplicationBuilder<IApplication> builder)
        {
            ArgumentNullException.ThrowIfNull(builder);
            if (FluentConfiguration.Containers.Count == 0)
            {
                throw new InvalidOperationException("At least one Azure Blob container must be configured.");
            }

            var clientOptions = new BlobClientOptions();
            FluentConfiguration.ClientOptionsConfiguration?.Invoke(clientOptions);

            foreach (var registration in FluentConfiguration.Containers)
            {
                var serviceClient = registration.ConnectionString is not null
                    ? new BlobServiceClient(registration.ConnectionString, clientOptions)
                    : new BlobServiceClient(registration.ServiceUri!, registration.Credential!, clientOptions);
                builder.Services.AddSingleton(serviceClient);
                builder.Services.AddSingleton<IStorageProvider>(services =>
                    new AzureBlobStorageProvider(
                        serviceClient.GetBlobContainerClient(registration.ContainerName),
                        registration.ContainerName,
                        registration.Name,
                        services.GetService<ILogger<AzureBlobStorageProvider>>()));
            }
        }

        /// <inheritdoc />
        public void ConfigureApplication(IApplication app)
        {
        }
    }

    /// <summary>
    /// Reads and writes blobs in an Azure Storage container.
    /// </summary>
    public sealed class AzureBlobStorageProvider : IStorageProvider
    {
        /// <summary>The provider type name.</summary>
        public const string ProviderType = "AzureBlob";

        private readonly BlobContainerClient containerClient;
        private readonly ILogger<AzureBlobStorageProvider> logger;

        /// <inheritdoc />
        public string Name { get; }

        /// <summary>Creates an Azure Blob Storage provider.</summary>
        public AzureBlobStorageProvider(
            BlobContainerClient containerClient,
            string containerName,
            string? name = null,
            ILogger<AzureBlobStorageProvider>? logger = null)
        {
            this.containerClient = containerClient ?? throw new ArgumentNullException(nameof(containerClient));
            ArgumentException.ThrowIfNullOrWhiteSpace(containerName);
            Name = name ?? $"{ProviderType}:{containerName}";
            this.logger = logger ?? NullLogger<AzureBlobStorageProvider>.Instance;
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
                return new BlobResult(BlobStatus.Rejected, "Azure Blob put requires a seekable stream");
            }

            var blobClient = containerClient.GetBlobClient(normalizedKey);
            if (options?.Overwrite == false)
            {
                try
                {
                    var exists = await blobClient.ExistsAsync(cancellationToken);
                    if (exists.Value)
                    {
                        return new BlobResult(BlobStatus.Rejected, "Blob already exists");
                    }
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

            var uploadOptions = new BlobUploadOptions
            {
                TransferOptions = new StorageTransferOptions
                {
                    MaximumConcurrency = 1
                }
            };
            if (options?.ContentType is not null)
            {
                uploadOptions.HttpHeaders = new BlobHttpHeaders { ContentType = options.ContentType };
            }

            if (options?.Metadata is not null)
            {
                uploadOptions.Metadata = new Dictionary<string, string>(options.Metadata);
            }

            if (options?.Overwrite == false)
            {
                uploadOptions.Conditions = new BlobRequestConditions { IfNoneMatch = ETag.All };
            }

            try
            {
                await blobClient.UploadAsync(content, uploadOptions, cancellationToken);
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
                var response = await containerClient
                    .GetBlobClient(normalizedKey)
                    .DownloadStreamingAsync(cancellationToken: cancellationToken);
                var details = response.Value.Details;
                var metadata = new BlobMetadata(
                    details.ContentType,
                    details.ContentLength,
                    details.ETag.ToString(),
                    details.LastModified,
                    ToCustomMetadata(details.Metadata));
                return new BlobResult<BlobContent>(
                    BlobStatus.Succeeded,
                    new BlobContent(response.Value.Content, metadata));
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
        public async Task<BlobResult<BlobMetadata>> GetMetadataAsync(
            string key,
            CancellationToken cancellationToken = default)
        {
            var normalizedKey = StorageKeys.Normalize(key);
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                var response = await containerClient
                    .GetBlobClient(normalizedKey)
                    .GetPropertiesAsync(cancellationToken: cancellationToken);
                var properties = response.Value;
                return new BlobResult<BlobMetadata>(BlobStatus.Succeeded, new BlobMetadata(
                    properties.ContentType,
                    properties.ContentLength,
                    properties.ETag.ToString(),
                    properties.LastModified,
                    ToCustomMetadata(properties.Metadata)));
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

        /// <inheritdoc />
        public async Task<BlobResult> DeleteAsync(
            string key,
            CancellationToken cancellationToken = default)
        {
            var normalizedKey = StorageKeys.Normalize(key);
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                var response = await containerClient
                    .GetBlobClient(normalizedKey)
                    .DeleteIfExistsAsync(cancellationToken: cancellationToken);
                return response.Value
                    ? new BlobResult(BlobStatus.Succeeded)
                    : new BlobResult(BlobStatus.NotFound, "Blob not found");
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
            try
            {
                await foreach (var blob in containerClient.GetBlobsAsync(
                    BlobTraits.None,
                    BlobStates.None,
                    validPrefix,
                    cancellationToken))
                {
                    items.Add(new BlobProperties(blob.Name, new BlobMetadata(
                        blob.Properties.ContentType,
                        blob.Properties.ContentLength,
                        blob.Properties.ETag?.ToString(),
                        blob.Properties.LastModified,
                        ToCustomMetadata(blob.Metadata))));
                }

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

        private static IReadOnlyDictionary<string, string>? ToCustomMetadata(
            IDictionary<string, string>? metadata) =>
            metadata is { Count: > 0 }
                ? new Dictionary<string, string>(metadata, StringComparer.OrdinalIgnoreCase)
                : null;

        private BlobResult MapException(Exception exception)
        {
            if (exception is RequestFailedException requestFailed)
            {
                if (requestFailed.Status == 409)
                {
                    return requestFailed.ErrorCode == "BlobAlreadyExists"
                        ? new BlobResult(BlobStatus.Rejected, "Blob already exists")
                        : new BlobResult(BlobStatus.Unavailable, $"HTTP 409 ({requestFailed.ErrorCode})");
                }

                return StorageHttpHelpers.MapHttpStatus(
                    (HttpStatusCode)requestFailed.Status,
                    requestFailed.ErrorCode,
                    Name,
                    logger,
                    "Blob not found");
            }

            logger.LogWarning(exception, "Azure Blob storage provider {Provider} failed", Name);
            return exception switch
            {
                OperationCanceledException => new BlobResult(BlobStatus.Unknown, "Azure Blob operation timed out"),
                HttpRequestException or IOException =>
                    new BlobResult(BlobStatus.Unknown, "Azure Blob network error"),
                _ => new BlobResult(BlobStatus.Unknown, "Azure Blob storage operation failed")
            };
        }

        private BlobResult<T> MapException<T>(Exception exception)
        {
            var result = MapException(exception);
            return new BlobResult<T>(result.Status, default, result.Detail);
        }
    }
}
