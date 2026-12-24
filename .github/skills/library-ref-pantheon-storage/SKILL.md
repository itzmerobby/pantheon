---
name: library-ref-pantheon-storage
description: User's guide on using the Pantheon.Storage NuGet package. Use when working with Pantheon.Storage.
---

# Pantheon.Storage

`Pantheon.Storage` defines provider-neutral blob storage contracts,
`StorageModule`, key validation, and `FakeStorageProvider`. It targets `net10.0`
and depends on `Pantheon` and `Microsoft.Extensions.Logging.Abstractions` `10.0.15`.

```shell
dotnet add package Pantheon.Storage
```

## Public API

Namespace `Pantheon.Storage`:

```csharp
public enum BlobStatus { Succeeded, NotFound, Rejected, Unavailable, Unknown }

public sealed record BlobResult(BlobStatus Status, string? Detail = null)
{
    public bool IsSuccess { get; }
}

public sealed record BlobResult<T>(BlobStatus Status, T? Value = default, string? Detail = null)
{
    public bool IsSuccess { get; }
}

public sealed record BlobMetadata(
    string? ContentType = null,
    long? ContentLength = null,
    string? ETag = null,
    DateTimeOffset? LastModified = null,
    IReadOnlyDictionary<string, string>? Metadata = null);

public sealed record BlobPutOptions(
    string? ContentType = null,
    IReadOnlyDictionary<string, string>? Metadata = null,
    bool Overwrite = true);

public sealed record BlobProperties(string Key, BlobMetadata Metadata);

public sealed record BlobContent(Stream Content, BlobMetadata Metadata)
    : IDisposable, IAsyncDisposable;

public static class StorageKeys
{
    public const int MaxLength = 1024;
    public static bool IsValid(string? key);
    public static string Normalize(string key);
    public static string? ValidatePrefix(string? prefix);
}

public interface IBlobStorage
{
    Task<BlobResult> PutAsync(string key, Stream content, BlobPutOptions? options = null, CancellationToken cancellationToken = default);
    Task<BlobResult<BlobContent>> TryGetAsync(string key, CancellationToken cancellationToken = default);
    Task<BlobResult<BlobMetadata>> GetMetadataAsync(string key, CancellationToken cancellationToken = default);
    Task<BlobResult> DeleteAsync(string key, CancellationToken cancellationToken = default);
    Task<BlobResult<IReadOnlyList<BlobProperties>>> ListAsync(string? prefix = null, CancellationToken cancellationToken = default);
}

public interface IStorageProvider : IBlobStorage { string Name { get; } }

public sealed class StorageModule : IModule<IApplication, IApplicationBuilder<IApplication>>
{
    public Type[] Dependencies { get; } // empty
    public void ConfigureBuilder(IApplicationBuilder<IApplication> builder);
    public void ConfigureApplication(IApplication app);
}

public sealed class FakeStorageProvider : IStorageProvider
{
    public const string ProviderType = "Fake";
    public string Name { get; init; } = ProviderType;
    public List<string> Operations { get; }
    public IReadOnlyDictionary<string, byte[]> Data { get; }
    public Func<string, BlobResult>? ResultFactory { get; set; }
    public BlobResult DefaultResult { get; set; }
    public void EnqueueResult(BlobResult result);
}
```

`StorageModule` has no dependencies and registers no services; it marks storage
support for provider modules. `CompositeStorageProvider` and `IBlobStorage`
registration live in `Pantheon.Storage.Composite`. Provider modules register
individual `IStorageProvider` services and declare `typeof(StorageModule)` as
their dependency.

## Keys, cancellation, and fake provider

- Keys must be non-empty, at most 1024 characters, `/` separated, with no
  empty, `.` or `..` segments, backslashes, or control characters. List prefixes
  may end with `/` and are matched as raw string prefixes on keys. Invalid keys
  and null content throw `ArgumentException` or `ArgumentNullException`.
- Caller-requested cancellation is rethrown; provider timeouts and network
  failures return `Unknown`.
- `FakeStorageProvider` stores bytes in memory, records operations as
  `"Operation:key"`, supports `EnqueueResult`/`ResultFactory`/`DefaultResult`,
  and never touches external storage.

## Composition

Register `StorageModule` and provider modules, then register
`CompositeStorageModule` from `library-ref-pantheon-storage-composite` to
compose providers into `IBlobStorage`. See `library-ref-pantheon-storage-local`,
`library-ref-pantheon-storage-s3`, and `library-ref-pantheon-storage-azure-blob`
for provider configuration.
