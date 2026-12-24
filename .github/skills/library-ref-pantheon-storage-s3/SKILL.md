---
name: library-ref-pantheon-storage-s3
description: User's guide on using the Pantheon.Storage.S3 NuGet package. Use when working with Pantheon.Storage.S3.
---

# Pantheon.Storage.S3

`Pantheon.Storage.S3` registers S3-compatible blob providers (AWS S3, MinIO,
Cloudflare R2). It targets `net10.0` and depends on `Pantheon.Storage`,
`Pantheon`, and `AWSSDK.S3` `4.1.100.2`.

```shell
dotnet add package Pantheon.Storage.S3
```

## Public API

Namespace `Pantheon.Storage.S3`:

```csharp
public sealed class S3StorageFluentConfiguration
{
    public Action<AmazonS3Config>? ClientConfiguration { get; }
    public S3StorageFluentConfiguration AddBucket(
        string bucketName,
        string region,
        string? serviceUrl = null,
        string? accessKeyId = null,
        string? secretAccessKey = null,
        bool forcePathStyle = false,
        string? name = null);
    public S3StorageFluentConfiguration ConfigureClient(Action<AmazonS3Config> configure);
}

public sealed class S3StorageModule :
    IConfigurableModule<IApplication, IApplicationBuilder<IApplication>, S3StorageFluentConfiguration>
{
    public S3StorageFluentConfiguration FluentConfiguration { get; }
    public Type[] Dependencies { get; } // [typeof(StorageModule)]
    public void ConfigureBuilder(IApplicationBuilder<IApplication> builder);
    public void ConfigureApplication(IApplication app);
}

public sealed class S3StorageProvider : IStorageProvider
{
    public const string ProviderType = "S3";
    public S3StorageProvider(
        IAmazonS3 client,
        string bucketName,
        ILogger<S3StorageProvider> logger,
        string? name = null);
    public string Name { get; }
}
```

`S3StorageModule` declares `typeof(StorageModule)` as a dependency, so add
`StorageModule` first. `ConfigureBuilder` throws `InvalidOperationException`
when no bucket is configured. Each bucket gets a singleton `IAmazonS3` client
owned by DI and a singleton `IStorageProvider` in registration order.
`Name` defaults to `S3:<bucketName>` unless `name` is supplied.

Omit both `accessKeyId` and `secretAccessKey` to use the default AWS credential
chain; supplying only one throws `ArgumentException`. Use `serviceUrl` and
`forcePathStyle: true` for MinIO/R2, and `ConfigureClient` for client options.

## Behavior and error mapping

- `PutAsync` requires a seekable stream to set `Content-Length`; non-seekable
  streams return `Rejected`. The caller's stream is not closed
  (`AutoCloseStream = false`). `Overwrite = false` checks object metadata first.
- `TryGetAsync` streams `GetObjectResponse.ResponseStream`; the caller owns
  disposal of `BlobContent`. `DeleteAsync` checks metadata first so missing
  objects return `NotFound`. `ListAsync` follows `ListObjectsV2` pagination.
- Metadata keys prefixed with `x-amz-meta-` are exposed without the prefix.

| HTTP status | `BlobStatus` |
| --- | --- |
| `404` | `NotFound` |
| `401`, `403`, `429` | `Unavailable` (`401`/`403` logged at error level) |
| Other `4xx` | `Rejected` |
| `5xx`, timeouts, network errors | `Unknown` |

Caller-requested cancellation is rethrown.
