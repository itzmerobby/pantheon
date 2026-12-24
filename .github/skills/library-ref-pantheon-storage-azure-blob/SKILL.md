---
name: library-ref-pantheon-storage-azure-blob
description: User's guide on using the Pantheon.Storage.AzureBlob NuGet package. Use when working with Pantheon.Storage.AzureBlob.
---

# Pantheon.Storage.AzureBlob

`Pantheon.Storage.AzureBlob` registers Azure Blob Storage providers. It targets
`net10.0` and depends on `Pantheon.Storage`, `Pantheon`, and
`Azure.Storage.Blobs` `12.30.2`.

```shell
dotnet add package Pantheon.Storage.AzureBlob
```

## Public API

Namespace `Pantheon.Storage.AzureBlob`:

```csharp
public sealed class AzureBlobStorageFluentConfiguration
{
    public Action<BlobClientOptions>? ClientOptionsConfiguration { get; }
    public AzureBlobStorageFluentConfiguration AddContainer(string connectionString, string containerName, string? name = null);
    public AzureBlobStorageFluentConfiguration AddContainer(Uri serviceUri, TokenCredential credential, string containerName, string? name = null);
    public AzureBlobStorageFluentConfiguration ConfigureClientOptions(Action<BlobClientOptions> configure);
}

public sealed class AzureBlobStorageModule :
    IConfigurableModule<IApplication, IApplicationBuilder<IApplication>, AzureBlobStorageFluentConfiguration>
{
    public AzureBlobStorageFluentConfiguration FluentConfiguration { get; }
    public Type[] Dependencies { get; } // [typeof(StorageModule)]
    public void ConfigureBuilder(IApplicationBuilder<IApplication> builder);
    public void ConfigureApplication(IApplication app);
}

public sealed class AzureBlobStorageProvider : IStorageProvider
{
    public const string ProviderType = "AzureBlob";
    public AzureBlobStorageProvider(
        BlobContainerClient containerClient,
        string containerName,
        string? name = null,
        ILogger<AzureBlobStorageProvider>? logger = null);
    public string Name { get; }
}
```

`AzureBlobStorageModule` declares `typeof(StorageModule)` as a dependency, so
add `StorageModule` first. `ConfigureBuilder` throws
`InvalidOperationException` when no container is configured. Each container's
`BlobServiceClient` and `IStorageProvider` are registered as singletons in
registration order. `Name` defaults to `AzureBlob:<containerName>` unless `name`
is supplied.

The `TokenCredential` overload supports Entra ID via any `Azure.Core`
`TokenCredential` (for example `DefaultAzureCredential` from the application's
`Azure.Identity` reference). `ConfigureClientOptions` customizes
`BlobClientOptions` before service clients are constructed.

## Behavior and error mapping

- `PutAsync` requires a seekable stream; the caller's stream is not disposed.
  `Overwrite = false` checks `ExistsAsync` and sets `IfNoneMatch = ETag.All`,
  returning `Rejected` if the blob exists.
- `TryGetAsync` uses `DownloadStreamingAsync`; the caller owns disposal of
  `BlobContent`. `DeleteAsync` uses `DeleteIfExistsAsync` and returns `NotFound`
  when no blob was deleted. `ListAsync` enumerates `GetBlobsAsync` with the
  given prefix.

| HTTP status / error code | `BlobStatus` |
| --- | --- |
| `404` | `NotFound` |
| `401`, `403`, `429`, `409` (except `BlobAlreadyExists`) | `Unavailable` (`401`/`403` logged at error level) |
| Other `4xx`, `409` with `BlobAlreadyExists` | `Rejected` |
| `5xx`, timeouts, network errors | `Unknown` |

Caller-requested cancellation is rethrown.
