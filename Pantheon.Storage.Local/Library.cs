using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Pantheon.Storage;

namespace Pantheon.Storage.Local
{
    /// <summary>
    /// Configuration for the local filesystem storage provider module.
    /// </summary>
    public sealed class LocalStorageFluentConfiguration
    {
        /// <summary>Gets the configured root directory, if set.</summary>
        public string? RootDirectory { get; private set; }

        /// <summary>Gets the optional provider name.</summary>
        public string? Name { get; private set; }

        /// <summary>Sets the directory that contains stored blobs.</summary>
        public LocalStorageFluentConfiguration UseRootDirectory(string path)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(path);
            RootDirectory = path;
            return this;
        }

        /// <summary>Sets the name reported by the provider.</summary>
        public LocalStorageFluentConfiguration UseName(string name)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            Name = name;
            return this;
        }
    }

    /// <summary>
    /// Registers a local filesystem storage provider. Add <see cref="StorageModule"/> first.
    /// </summary>
    public sealed class LocalStorageModule :
        IConfigurableModule<IApplication, IApplicationBuilder<IApplication>, LocalStorageFluentConfiguration>
    {
        /// <inheritdoc />
        public LocalStorageFluentConfiguration FluentConfiguration { get; } = new();

        /// <inheritdoc />
        public Type[] Dependencies => [typeof(StorageModule)];

        /// <inheritdoc />
        public void ConfigureBuilder(IApplicationBuilder<IApplication> builder)
        {
            ArgumentNullException.ThrowIfNull(builder);
            var rootDirectory = FluentConfiguration.RootDirectory
                ?? throw new InvalidOperationException("A root directory must be configured for local storage.");

            var fullRoot = Path.GetFullPath(rootDirectory);
            Directory.CreateDirectory(fullRoot);

            builder.Services.AddTransient<IStorageProvider>(services =>
                new LocalStorageProvider(
                    fullRoot,
                    FluentConfiguration.Name,
                    services.GetService<ILogger<LocalStorageProvider>>()));
        }

        /// <inheritdoc />
        public void ConfigureApplication(IApplication app)
        {
        }
    }

    /// <summary>
    /// Reads and writes blobs as files beneath a root directory.
    /// </summary>
    public sealed class LocalStorageProvider : IStorageProvider
    {
        /// <summary>The provider type name.</summary>
        public const string ProviderType = "Local";

        private const string MetadataDirectory = ".pantheon-metadata";

        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
        private static readonly StringComparison PathComparison =
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

        private readonly string rootDirectory;
        private readonly ILogger<LocalStorageProvider> logger;

        /// <inheritdoc />
        public string Name { get; }

        /// <summary>Creates a local filesystem storage provider.</summary>
        public LocalStorageProvider(
            string rootDirectory,
            string? name = null,
            ILogger<LocalStorageProvider>? logger = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(rootDirectory);
            var fullRoot = Path.GetFullPath(rootDirectory);
            var trimmedRoot = fullRoot.TrimEnd(
                Path.DirectorySeparatorChar,
                Path.AltDirectorySeparatorChar);
            var resolvedRoot = trimmedRoot.Length == 0
                ? Path.GetPathRoot(fullRoot) ?? fullRoot
                : trimmedRoot;
            this.rootDirectory = resolvedRoot;

            Name = name ?? ProviderType;
            this.logger = logger ?? NullLogger<LocalStorageProvider>.Instance;
            Directory.CreateDirectory(resolvedRoot);
        }

        private string RootPrefix =>
            rootDirectory.EndsWith(Path.DirectorySeparatorChar)
                ? rootDirectory
                : rootDirectory + Path.DirectorySeparatorChar;

        /// <inheritdoc />
        public async Task<BlobResult> PutAsync(
            string key,
            Stream content,
            BlobPutOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(content);
            cancellationToken.ThrowIfCancellationRequested();

            if (!TryResolvePath(key, out var path, out var rejection))
            {
                return rejection!;
            }

            var metadataPath = GetMetadataPath(key);
            if (options?.Overwrite == false && File.Exists(path))
            {
                return new BlobResult(BlobStatus.Rejected, "Blob already exists");
            }

            var temporaryPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                var directory = Path.GetDirectoryName(path);
                if (directory is not null)
                {
                    Directory.CreateDirectory(directory);
                }

                await using (var fileStream = new FileStream(
                    temporaryPath,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None,
                    bufferSize: 81920,
                    useAsync: true))
                {
                    await content.CopyToAsync(fileStream, cancellationToken);
                }

                if (options?.ContentType is not null || options?.Metadata is not null)
                {
                    await SaveSidecarAsync(
                        metadataPath,
                        new StoredSidecar(options.ContentType, options.Metadata),
                        cancellationToken);
                }
                else if (options?.Overwrite != false && File.Exists(metadataPath))
                {
                    File.Delete(metadataPath);
                }

                File.Move(temporaryPath, path, overwrite: true);
                return new BlobResult(BlobStatus.Succeeded);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                TryDelete(temporaryPath);
                return MapException(exception);
            }
        }

        /// <inheritdoc />
        public Task<BlobResult<BlobContent>> TryGetAsync(
            string key,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!TryResolvePath(key, out var path, out var rejection))
            {
                return Task.FromResult(new BlobResult<BlobContent>(rejection!.Status, null, rejection.Detail));
            }

            if (!File.Exists(path))
            {
                return Task.FromResult(
                    new BlobResult<BlobContent>(BlobStatus.NotFound, null, "Blob not found"));
            }

            try
            {
                var stream = new FileStream(
                    path,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.Read,
                    bufferSize: 81920,
                    useAsync: true);
                var metadata = BuildMetadata(key, new FileInfo(path), ReadSidecar(key));
                return Task.FromResult(
                    new BlobResult<BlobContent>(BlobStatus.Succeeded, new BlobContent(stream, metadata)));
            }
            catch (Exception exception)
            {
                return Task.FromResult(MapException<BlobContent>(exception));
            }
        }

        /// <inheritdoc />
        public Task<BlobResult<BlobMetadata>> GetMetadataAsync(
            string key,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!TryResolvePath(key, out var path, out var rejection))
            {
                return Task.FromResult(new BlobResult<BlobMetadata>(rejection!.Status, null, rejection.Detail));
            }

            if (!File.Exists(path))
            {
                return Task.FromResult(
                    new BlobResult<BlobMetadata>(BlobStatus.NotFound, null, "Blob not found"));
            }

            try
            {
                var metadata = BuildMetadata(key, new FileInfo(path), ReadSidecar(key));
                return Task.FromResult(new BlobResult<BlobMetadata>(BlobStatus.Succeeded, metadata));
            }
            catch (Exception exception)
            {
                return Task.FromResult(MapException<BlobMetadata>(exception));
            }
        }

        /// <inheritdoc />
        public Task<BlobResult> DeleteAsync(
            string key,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!TryResolvePath(key, out var path, out var rejection))
            {
                return Task.FromResult(rejection!);
            }

            try
            {
                if (!File.Exists(path))
                {
                    return Task.FromResult(new BlobResult(BlobStatus.NotFound, "Blob not found"));
                }

                File.Delete(path);
                TryDelete(GetMetadataPath(key));
                return Task.FromResult(new BlobResult(BlobStatus.Succeeded));
            }
            catch (Exception exception)
            {
                return Task.FromResult(MapException(exception));
            }
        }

        /// <inheritdoc />
        public Task<BlobResult<IReadOnlyList<BlobProperties>>> ListAsync(
            string? prefix = null,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string validPrefix;
            try
            {
                validPrefix = StorageKeys.ValidatePrefix(prefix) ?? string.Empty;
            }
            catch (ArgumentException exception)
            {
                return Task.FromResult(
                    new BlobResult<IReadOnlyList<BlobProperties>>(
                        BlobStatus.Rejected,
                        Detail: exception.Message));
            }

            try
            {
                var searchRoot = validPrefix.Length == 0
                    ? rootDirectory
                    : Path.GetDirectoryName(Path.Combine(rootDirectory, validPrefix.Replace('/', Path.DirectorySeparatorChar)))
                        ?? rootDirectory;
                if (!Directory.Exists(searchRoot))
                {
                    return Task.FromResult(
                        new BlobResult<IReadOnlyList<BlobProperties>>(
                            BlobStatus.Succeeded,
                            Array.Empty<BlobProperties>()));
                }

                IReadOnlyList<BlobProperties> items = Directory
                    .EnumerateFiles(searchRoot, "*", SearchOption.AllDirectories)
                    .Where(path => !IsMetadataOrTemporaryPath(path))
                    .Select(path => (Path: path, Key: GetRelativeKey(path)))
                    .Where(entry => entry.Key is not null
                        && (validPrefix.Length == 0
                            || entry.Key.StartsWith(validPrefix, StringComparison.Ordinal)))
                    .OrderBy(entry => entry.Key, StringComparer.Ordinal)
                    .Select(entry => new BlobProperties(
                        entry.Key!,
                        BuildMetadata(entry.Key!, new FileInfo(entry.Path), ReadSidecar(entry.Key!))))
                    .ToArray();

                return Task.FromResult(
                    new BlobResult<IReadOnlyList<BlobProperties>>(BlobStatus.Succeeded, items));
            }
            catch (Exception exception)
            {
                return Task.FromResult(MapException<IReadOnlyList<BlobProperties>>(exception));
            }
        }

        private bool TryResolvePath(string key, out string path, out BlobResult? rejection)
        {
            try
            {
                var normalized = StorageKeys.Normalize(key);
                var relative = normalized.Replace('/', Path.DirectorySeparatorChar);
                var fullPath = Path.GetFullPath(Path.Combine(rootDirectory, relative));
                if (!fullPath.StartsWith(RootPrefix, PathComparison))
                {
                    rejection = new BlobResult(BlobStatus.Rejected, "The storage key escapes the root directory");
                    path = string.Empty;
                    return false;
                }

                var segments = normalized.Split('/');
                if (segments.Any(segment => segment.Equals(MetadataDirectory, StringComparison.OrdinalIgnoreCase)
                    || segment.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
                    || segment.Contains(':')))
                {
                    rejection = new BlobResult(
                        BlobStatus.Rejected,
                        "The storage key contains characters invalid for the local filesystem");
                    path = string.Empty;
                    return false;
                }

                path = fullPath;
                rejection = null;
                return true;
            }
            catch (ArgumentException exception)
            {
                rejection = new BlobResult(BlobStatus.Rejected, exception.Message);
                path = string.Empty;
                return false;
            }
        }

        private string GetMetadataPath(string key)
        {
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
            return Path.Combine(rootDirectory, MetadataDirectory, hash + ".json");
        }

        private StoredSidecar? ReadSidecar(string key)
        {
            var metadataPath = GetMetadataPath(key);
            if (!File.Exists(metadataPath))
            {
                return null;
            }

            try
            {
                return JsonSerializer.Deserialize<StoredSidecar>(
                    File.ReadAllText(metadataPath, Encoding.UTF8),
                    JsonOptions);
            }
            catch (Exception exception) when (exception is IOException or JsonException or UnauthorizedAccessException)
            {
                logger.LogWarning(exception, "Could not read local storage metadata for key {Key}", key);
                return null;
            }
        }

        private static async Task SaveSidecarAsync(
            string metadataPath,
            StoredSidecar sidecar,
            CancellationToken cancellationToken)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(metadataPath)!);
            var temporaryPath = metadataPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                await File.WriteAllTextAsync(
                    temporaryPath,
                    JsonSerializer.Serialize(sidecar, JsonOptions),
                    Encoding.UTF8,
                    cancellationToken);
                File.Move(temporaryPath, metadataPath, overwrite: true);
            }
            finally
            {
                TryDelete(temporaryPath);
            }
        }

        private static BlobMetadata BuildMetadata(string key, FileInfo fileInfo, StoredSidecar? sidecar) =>
            new(
                sidecar?.ContentType,
                fileInfo.Length,
                $"\"{fileInfo.Length:x}-{fileInfo.LastWriteTimeUtc.Ticks:x}\"",
                fileInfo.LastWriteTimeUtc,
                sidecar?.Metadata is null ? null : new Dictionary<string, string>(sidecar.Metadata));

        private string? GetRelativeKey(string path)
        {
            if (!path.StartsWith(RootPrefix, PathComparison))
            {
                return null;
            }

            var relative = path[RootPrefix.Length..]
                .Replace(Path.DirectorySeparatorChar, '/')
                .Replace(Path.AltDirectorySeparatorChar, '/');
            return StorageKeys.IsValid(relative) ? relative : null;
        }

        private bool IsMetadataOrTemporaryPath(string path)
        {
            var relative = Path.GetRelativePath(rootDirectory, path);
            var segments = relative.Split(
                [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
                StringSplitOptions.RemoveEmptyEntries);
            return segments.Length > 0
                && (segments[0].Equals(MetadataDirectory, StringComparison.OrdinalIgnoreCase)
                    || path.EndsWith(".tmp", StringComparison.Ordinal));
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        private BlobResult MapException(Exception exception)
        {
            logger.LogWarning(exception, "Local storage provider {Provider} failed", Name);
            return exception switch
            {
                FileNotFoundException or DirectoryNotFoundException =>
                    new BlobResult(BlobStatus.NotFound, "Blob not found"),
                UnauthorizedAccessException =>
                    new BlobResult(BlobStatus.Unavailable, "Access denied to the local storage root"),
                _ => new BlobResult(BlobStatus.Unknown, "Local storage operation failed")
            };
        }

        private BlobResult<T> MapException<T>(Exception exception)
        {
            var result = MapException(exception);
            return new BlobResult<T>(result.Status, default, result.Detail);
        }

        private sealed record StoredSidecar(string? ContentType, IReadOnlyDictionary<string, string>? Metadata);
    }
}
