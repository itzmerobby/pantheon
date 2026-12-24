using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Pantheon.Storage
{
    /// <summary>
    /// The outcome of a blob storage operation.
    /// </summary>
    public enum BlobStatus
    {
        Succeeded,
        NotFound,
        Rejected,
        Unavailable,
        Unknown
    }

    /// <summary>
    /// The result of a blob storage operation without a return value.
    /// </summary>
    public sealed record BlobResult(BlobStatus Status, string? Detail = null)
    {
        /// <summary>Gets whether the operation succeeded.</summary>
        public bool IsSuccess => Status == BlobStatus.Succeeded;
    }

    /// <summary>
    /// The result of a blob storage operation with a return value.
    /// </summary>
    public sealed record BlobResult<T>(BlobStatus Status, T? Value = default, string? Detail = null)
    {
        /// <summary>Gets whether the operation succeeded.</summary>
        public bool IsSuccess => Status == BlobStatus.Succeeded;
    }

    /// <summary>
    /// Metadata describing a stored blob.
    /// </summary>
    public sealed record BlobMetadata(
        string? ContentType = null,
        long? ContentLength = null,
        string? ETag = null,
        DateTimeOffset? LastModified = null,
        IReadOnlyDictionary<string, string>? Metadata = null);

    /// <summary>
    /// Options applied when writing a blob.
    /// </summary>
    public sealed record BlobPutOptions(
        string? ContentType = null,
        IReadOnlyDictionary<string, string>? Metadata = null,
        bool Overwrite = true);

    /// <summary>
    /// A blob key and its metadata, used in listings.
    /// </summary>
    public sealed record BlobProperties(string Key, BlobMetadata Metadata);

    /// <summary>
    /// A blob's readable content and metadata. The caller owns disposal of the stream.
    /// </summary>
    public sealed record BlobContent(Stream Content, BlobMetadata Metadata) : IDisposable, IAsyncDisposable
    {
        /// <inheritdoc />
        public void Dispose() => Content.Dispose();

        /// <inheritdoc />
        public ValueTask DisposeAsync() => Content.DisposeAsync();
    }

    /// <summary>
    /// Validates and normalizes blob keys across storage providers.
    /// </summary>
    public static class StorageKeys
    {
        /// <summary>The maximum permitted key length.</summary>
        public const int MaxLength = 1024;

        /// <summary>
        /// Determines whether the supplied key is valid.
        /// </summary>
        public static bool IsValid(string? key)
        {
            if (string.IsNullOrEmpty(key) || key.Length > MaxLength)
            {
                return false;
            }

            if (key[0] == '/' || key[^1] == '/')
            {
                return false;
            }

            var segmentStart = 0;
            for (var index = 0; index < key.Length; index++)
            {
                var character = key[index];
                if (character == '\\' || char.IsControl(character))
                {
                    return false;
                }

                if (character != '/')
                {
                    continue;
                }

                var segment = key.AsSpan(segmentStart, index - segmentStart);
                if (segment.IsEmpty || segment.SequenceEqual(".".AsSpan()) || segment.SequenceEqual("..".AsSpan()))
                {
                    return false;
                }

                segmentStart = index + 1;
            }

            var lastSegment = key.AsSpan(segmentStart);
            return !lastSegment.IsEmpty
                && !lastSegment.SequenceEqual(".".AsSpan())
                && !lastSegment.SequenceEqual("..".AsSpan());
        }

        /// <summary>
        /// Returns the normalized key or throws <see cref="ArgumentException"/> when invalid.
        /// </summary>
        public static string Normalize(string key)
        {
            ArgumentException.ThrowIfNullOrEmpty(key);
            if (!IsValid(key))
            {
                throw new ArgumentException(
                    "The storage key must be non-empty, at most 1024 characters, '/' separated with no empty, '.' or '..' segments, and must not contain backslashes or control characters.",
                    nameof(key));
            }

            return key;
        }

        /// <summary>
        /// Validates an optional list prefix, allowing trailing '/', and returns
        /// the prefix unchanged or throws <see cref="ArgumentException"/> when invalid.
        /// </summary>
        public static string? ValidatePrefix(string? prefix)
        {
            if (string.IsNullOrEmpty(prefix))
            {
                return null;
            }

            var trimmed = prefix.TrimEnd('/');
            if (trimmed.Length == 0)
            {
                throw new ArgumentException(
                    "The storage prefix cannot consist only of '/'.",
                    nameof(prefix));
            }

            _ = Normalize(trimmed);
            return prefix;
        }
    }

    /// <summary>
    /// Reads and writes blobs through one storage backend.
    /// </summary>
    public interface IBlobStorage
    {
        /// <summary>Writes or overwrites a blob.</summary>
        Task<BlobResult> PutAsync(
            string key,
            Stream content,
            BlobPutOptions? options = null,
            CancellationToken cancellationToken = default);

        /// <summary>Opens a blob for reading, or reports <see cref="BlobStatus.NotFound"/>.</summary>
        Task<BlobResult<BlobContent>> TryGetAsync(
            string key,
            CancellationToken cancellationToken = default);

        /// <summary>Reads a blob's metadata, or reports <see cref="BlobStatus.NotFound"/>.</summary>
        Task<BlobResult<BlobMetadata>> GetMetadataAsync(
            string key,
            CancellationToken cancellationToken = default);

        /// <summary>Deletes a blob, or reports <see cref="BlobStatus.NotFound"/>.</summary>
        Task<BlobResult> DeleteAsync(
            string key,
            CancellationToken cancellationToken = default);

        /// <summary>Lists blobs whose keys start with the optional prefix.</summary>
        Task<BlobResult<IReadOnlyList<BlobProperties>>> ListAsync(
            string? prefix = null,
            CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// A named storage backend composed by <c>Pantheon.Storage.Composite</c>.
    /// </summary>
    public interface IStorageProvider : IBlobStorage
    {
        /// <summary>Gets the provider name.</summary>
        string Name { get; }
    }

    /// <summary>
    /// Marks storage support for provider modules. Register the composite storage
    /// module from <c>Pantheon.Storage.Composite</c> to expose <see cref="IBlobStorage"/>.
    /// </summary>
    public sealed class StorageModule : IModule<IApplication, IApplicationBuilder<IApplication>>
    {
        /// <inheritdoc />
        public Type[] Dependencies => [];

        /// <inheritdoc />
        public void ConfigureBuilder(IApplicationBuilder<IApplication> builder)
        {
            ArgumentNullException.ThrowIfNull(builder);
        }

        /// <inheritdoc />
        public void ConfigureApplication(IApplication app)
        {
        }
    }

    /// <summary>
    /// In-memory provider for tests and local development. It never touches external storage.
    /// </summary>
    public sealed class FakeStorageProvider : IStorageProvider
    {
        /// <summary>The provider type name.</summary>
        public const string ProviderType = "Fake";

        private readonly Dictionary<string, StoredBlob> blobs = new(StringComparer.Ordinal);
        private readonly Queue<BlobResult> queuedResults = new();
        private BlobResult defaultResult = new(BlobStatus.Succeeded);

        /// <inheritdoc />
        public string Name { get; init; } = ProviderType;

        /// <summary>Gets the operations recorded in order, formatted as "Operation:key".</summary>
        public List<string> Operations { get; } = [];

        /// <summary>Gets the stored blob data by key.</summary>
        public IReadOnlyDictionary<string, byte[]> Data =>
            blobs.ToDictionary(entry => entry.Key, entry => entry.Value.Data, StringComparer.Ordinal);

        /// <summary>Gets or sets a result factory used when no result is queued.</summary>
        public Func<string, BlobResult>? ResultFactory { get; set; }

        /// <summary>Gets or sets the fallback result for all operations.</summary>
        public BlobResult DefaultResult
        {
            get => defaultResult;
            set => defaultResult = value;
        }

        /// <summary>Queues a result for the next operation.</summary>
        public void EnqueueResult(BlobResult result) => queuedResults.Enqueue(result);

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
            Operations.Add($"Put:{normalizedKey}");

            var outcome = NextResult(normalizedKey);
            if (!outcome.IsSuccess)
            {
                return outcome;
            }

            if (blobs.ContainsKey(normalizedKey) && options?.Overwrite == false)
            {
                return new BlobResult(BlobStatus.Rejected, "Blob already exists");
            }

            using var buffer = new MemoryStream();
            await content.CopyToAsync(buffer, cancellationToken);
            var data = buffer.ToArray();
            var metadata = new BlobMetadata(
                options?.ContentType,
                data.Length,
                $"\"{Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(data))[..16]}\"",
                DateTimeOffset.UtcNow,
                options?.Metadata is null ? null : new Dictionary<string, string>(options.Metadata));
            blobs[normalizedKey] = new StoredBlob(data, metadata);
            return outcome;
        }

        /// <inheritdoc />
        public Task<BlobResult<BlobContent>> TryGetAsync(
            string key,
            CancellationToken cancellationToken = default)
        {
            var normalizedKey = StorageKeys.Normalize(key);
            cancellationToken.ThrowIfCancellationRequested();
            Operations.Add($"TryGet:{normalizedKey}");

            var outcome = NextResult(normalizedKey);
            if (!outcome.IsSuccess)
            {
                return Task.FromResult(new BlobResult<BlobContent>(outcome.Status, null, outcome.Detail));
            }

            if (!blobs.TryGetValue(normalizedKey, out var blob))
            {
                return Task.FromResult(new BlobResult<BlobContent>(BlobStatus.NotFound, null, "Blob not found"));
            }

            var content = new BlobContent(new MemoryStream(blob.Data, writable: false), blob.Metadata);
            return Task.FromResult(new BlobResult<BlobContent>(BlobStatus.Succeeded, content));
        }

        /// <inheritdoc />
        public Task<BlobResult<BlobMetadata>> GetMetadataAsync(
            string key,
            CancellationToken cancellationToken = default)
        {
            var normalizedKey = StorageKeys.Normalize(key);
            cancellationToken.ThrowIfCancellationRequested();
            Operations.Add($"GetMetadata:{normalizedKey}");

            var outcome = NextResult(normalizedKey);
            if (!outcome.IsSuccess)
            {
                return Task.FromResult(new BlobResult<BlobMetadata>(outcome.Status, null, outcome.Detail));
            }

            if (!blobs.TryGetValue(normalizedKey, out var blob))
            {
                return Task.FromResult(new BlobResult<BlobMetadata>(BlobStatus.NotFound, null, "Blob not found"));
            }

            return Task.FromResult(new BlobResult<BlobMetadata>(BlobStatus.Succeeded, blob.Metadata));
        }

        /// <inheritdoc />
        public Task<BlobResult> DeleteAsync(
            string key,
            CancellationToken cancellationToken = default)
        {
            var normalizedKey = StorageKeys.Normalize(key);
            cancellationToken.ThrowIfCancellationRequested();
            Operations.Add($"Delete:{normalizedKey}");

            var outcome = NextResult(normalizedKey);
            if (!outcome.IsSuccess)
            {
                return Task.FromResult(outcome);
            }

            return Task.FromResult(blobs.Remove(normalizedKey)
                ? new BlobResult(BlobStatus.Succeeded)
                : new BlobResult(BlobStatus.NotFound, "Blob not found"));
        }

        /// <inheritdoc />
        public Task<BlobResult<IReadOnlyList<BlobProperties>>> ListAsync(
            string? prefix = null,
            CancellationToken cancellationToken = default)
        {
            var validPrefix = StorageKeys.ValidatePrefix(prefix);
            cancellationToken.ThrowIfCancellationRequested();
            Operations.Add($"List:{validPrefix ?? string.Empty}");

            var outcome = NextResult(validPrefix ?? string.Empty);
            if (!outcome.IsSuccess)
            {
                return Task.FromResult(
                    new BlobResult<IReadOnlyList<BlobProperties>>(outcome.Status, null, outcome.Detail));
            }

            IReadOnlyList<BlobProperties> items = blobs
                .Where(entry => validPrefix is null
                    || entry.Key.StartsWith(validPrefix, StringComparison.Ordinal))
                .OrderBy(entry => entry.Key, StringComparer.Ordinal)
                .Select(entry => new BlobProperties(entry.Key, entry.Value.Metadata))
                .ToArray();
            return Task.FromResult(new BlobResult<IReadOnlyList<BlobProperties>>(BlobStatus.Succeeded, items));
        }

        private BlobResult NextResult(string key)
        {
            if (queuedResults.Count > 0)
            {
                return queuedResults.Dequeue();
            }

            return ResultFactory?.Invoke(key) ?? defaultResult;
        }

        private sealed record StoredBlob(byte[] Data, BlobMetadata Metadata);
    }

    internal static class StorageHttpHelpers
    {
        public static async Task<string?> TryReadErrorCodeAsync(
            HttpResponseMessage response,
            CancellationToken cancellationToken)
        {
            try
            {
                await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
                using var document = await JsonDocument.ParseAsync(
                    stream,
                    cancellationToken: cancellationToken);
                if (document.RootElement.ValueKind == JsonValueKind.Object)
                {
                    if (document.RootElement.TryGetProperty("code", out var code)
                        && code.ValueKind == JsonValueKind.String)
                    {
                        return code.GetString();
                    }

                    if (document.RootElement.TryGetProperty("Code", out var upperCode)
                        && upperCode.ValueKind == JsonValueKind.String)
                    {
                        return upperCode.GetString();
                    }
                }
            }
            catch (JsonException)
            {
            }
            catch (IOException)
            {
            }

            return null;
        }

        public static BlobResult MapHttpStatus(
            HttpStatusCode status,
            string? errorCode,
            string providerName,
            ILogger logger,
            string? notFoundMessage = null)
        {
            var code = string.IsNullOrWhiteSpace(errorCode) ? "none" : errorCode;
            var statusCode = (int)status;
            var detail = $"HTTP {statusCode} ({code})";

            if (status == HttpStatusCode.NotFound)
            {
                return new BlobResult(BlobStatus.NotFound, notFoundMessage ?? detail);
            }

            if (status == HttpStatusCode.TooManyRequests)
            {
                return new BlobResult(BlobStatus.Unavailable, detail);
            }

            if (status >= HttpStatusCode.InternalServerError)
            {
                return new BlobResult(BlobStatus.Unknown, $"HTTP {statusCode}");
            }

            if (status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                logger.LogError(
                    "Storage provider {Provider} rejected authentication or access (HTTP {Status}, error {ErrorCode}). Check the credentials and container or bucket permissions.",
                    providerName,
                    statusCode,
                    code);
                return new BlobResult(BlobStatus.Unavailable, detail);
            }

            if (statusCode is >= 400 and < 500)
            {
                return new BlobResult(BlobStatus.Rejected, detail);
            }

            return new BlobResult(BlobStatus.Unknown, $"HTTP {statusCode}");
        }
    }
}
