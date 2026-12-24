using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Pantheon.Storage;

namespace Pantheon.Storage.Composite
{
    /// <summary>
    /// Tries registered storage providers in registration order. Succeeded and
    /// Rejected stop processing; NotFound, Unavailable, and Unknown continue.
    /// </summary>
    public sealed class CompositeStorageProvider : IBlobStorage
    {
        private readonly IReadOnlyList<IStorageProvider> providers;
        private readonly ILogger<CompositeStorageProvider> logger;

        /// <summary>Creates a storage service over the supplied providers.</summary>
        public CompositeStorageProvider(
            IEnumerable<IStorageProvider> providers,
            ILogger<CompositeStorageProvider>? logger = null)
        {
            ArgumentNullException.ThrowIfNull(providers);
            this.providers = providers.ToArray();
            this.logger = logger ?? NullLogger<CompositeStorageProvider>.Instance;
        }

        /// <inheritdoc />
        public async Task<BlobResult> PutAsync(
            string key,
            Stream content,
            BlobPutOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(content);
            StorageKeys.Normalize(key);

            var isSeekable = content.CanSeek;
            if (providers.Count > 1 && !isSeekable)
            {
                return new BlobResult(BlobStatus.Rejected, "A seekable stream is required for provider failover");
            }

            var initialPosition = isSeekable ? content.Position : 0;
            return await TryEachAsync(
                provider =>
                {
                    if (isSeekable)
                    {
                        content.Position = initialPosition;
                    }

                    return provider.PutAsync(key, content, options, cancellationToken);
                },
                result => result.Status is BlobStatus.NotFound or BlobStatus.Unavailable or BlobStatus.Unknown,
                "Put",
                cancellationToken);
        }

        /// <inheritdoc />
        public async Task<BlobResult<BlobContent>> TryGetAsync(
            string key,
            CancellationToken cancellationToken = default)
        {
            StorageKeys.Normalize(key);
            BlobResult<BlobContent>? lastResult = null;

            foreach (var provider in providers)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var result = await provider.TryGetAsync(key, cancellationToken);
                if (!ShouldContinue(result))
                {
                    return result;
                }

                if (result.Value is not null)
                {
                    await result.Value.DisposeAsync();
                }

                LogContinuation(provider.Name, "TryGet", result.Status, result.Detail);
                lastResult = result;
            }

            return lastResult ?? new BlobResult<BlobContent>(
                BlobStatus.Unavailable,
                Detail: "No storage providers configured");
        }

        /// <inheritdoc />
        public Task<BlobResult<BlobMetadata>> GetMetadataAsync(
            string key,
            CancellationToken cancellationToken = default)
        {
            StorageKeys.Normalize(key);
            return TryEachAsync(
                provider => provider.GetMetadataAsync(key, cancellationToken),
                result => result.Status is BlobStatus.NotFound or BlobStatus.Unavailable or BlobStatus.Unknown,
                "GetMetadata",
                cancellationToken);
        }

        /// <inheritdoc />
        public Task<BlobResult> DeleteAsync(
            string key,
            CancellationToken cancellationToken = default)
        {
            StorageKeys.Normalize(key);
            return TryEachAsync(
                provider => provider.DeleteAsync(key, cancellationToken),
                result => result.Status is BlobStatus.NotFound or BlobStatus.Unavailable or BlobStatus.Unknown,
                "Delete",
                cancellationToken);
        }

        /// <inheritdoc />
        public Task<BlobResult<IReadOnlyList<BlobProperties>>> ListAsync(
            string? prefix = null,
            CancellationToken cancellationToken = default)
        {
            var validPrefix = StorageKeys.ValidatePrefix(prefix);

            return TryEachAsync(
                provider => provider.ListAsync(validPrefix, cancellationToken),
                result => result.Status is BlobStatus.Unavailable or BlobStatus.Unknown,
                "List",
                cancellationToken);
        }

        private static bool ShouldContinue<T>(BlobResult<T> result) =>
            result.Status is BlobStatus.NotFound or BlobStatus.Unavailable or BlobStatus.Unknown;

        private async Task<BlobResult> TryEachAsync(
            Func<IStorageProvider, Task<BlobResult>> operation,
            Func<BlobResult, bool> shouldContinue,
            string operationName,
            CancellationToken cancellationToken)
        {
            BlobResult? lastResult = null;

            foreach (var provider in providers)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var result = await operation(provider);
                if (!shouldContinue(result))
                {
                    return result;
                }

                LogContinuation(provider.Name, operationName, result.Status, result.Detail);
                lastResult = result;
            }

            return lastResult ?? new BlobResult(BlobStatus.Unavailable, "No storage providers configured");
        }

        private async Task<BlobResult<T>> TryEachAsync<T>(
            Func<IStorageProvider, Task<BlobResult<T>>> operation,
            Func<BlobResult<T>, bool> shouldContinue,
            string operationName,
            CancellationToken cancellationToken)
        {
            BlobResult<T>? lastResult = null;

            foreach (var provider in providers)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var result = await operation(provider);
                if (!shouldContinue(result))
                {
                    return result;
                }

                LogContinuation(provider.Name, operationName, result.Status, result.Detail);
                lastResult = result;
            }

            return lastResult ?? new BlobResult<T>(
                BlobStatus.Unavailable,
                Detail: "No storage providers configured");
        }

        private void LogContinuation(string providerName, string operationName, BlobStatus status, string? detail) =>
            logger.LogDebug(
                "Storage provider {Provider} did not complete {Operation}: {Status} ({Detail}). Trying the next provider.",
                providerName,
                operationName,
                status,
                detail);
    }

    /// <summary>
    /// Registers the composite blob storage service by discovering
    /// <see cref="IStorageProvider"/> services through
    /// <c>GetServices&lt;IStorageProvider&gt;()</c>. Add provider modules before
    /// this module.
    /// </summary>
    public sealed class CompositeStorageModule : IModule<IApplication, IApplicationBuilder<IApplication>>
    {
        /// <inheritdoc />
        public Type[] Dependencies => [typeof(StorageModule)];

        /// <inheritdoc />
        public void ConfigureBuilder(IApplicationBuilder<IApplication> builder)
        {
            ArgumentNullException.ThrowIfNull(builder);
            builder.Services.AddScoped<CompositeStorageProvider>(services =>
                new CompositeStorageProvider(
                    services.GetServices<IStorageProvider>(),
                    services.GetService<ILogger<CompositeStorageProvider>>()));
            builder.Services.AddScoped<IBlobStorage>(
                services => services.GetRequiredService<CompositeStorageProvider>());
        }

        /// <inheritdoc />
        public void ConfigureApplication(IApplication app)
        {
        }
    }
}
