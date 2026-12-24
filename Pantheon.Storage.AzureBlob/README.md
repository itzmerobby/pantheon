# Pantheon.Storage.AzureBlob

`Pantheon.Storage.AzureBlob` adds an Azure Blob Storage provider to
`Pantheon.Storage`.

```shell
dotnet add package Pantheon.Storage.AzureBlob
```

Configure one or more containers and register `AzureBlobStorageModule` after
`StorageModule`. A connection string works for shared-key and SAS credentials:

```csharp
application.AddModule<StorageModule>();
application.AddModule<AzureBlobStorageModule, AzureBlobStorageFluentConfiguration>(
    configuration => configuration.AddContainer(
        Environment.GetEnvironmentVariable("AZURE_STORAGE_CONNECTION_STRING")
            ?? throw new InvalidOperationException("Set AZURE_STORAGE_CONNECTION_STRING."),
        "uploads"));
```

For Entra ID authentication, pass a service URI and a `TokenCredential` (for
example `new DefaultAzureCredential()` from the `Azure.Identity` package, which
the application references separately):

```csharp
configuration.AddContainer(
    new Uri("https://account.blob.core.windows.net"),
    new DefaultAzureCredential(),
    "uploads");
```

`ConfigureClientOptions` customizes `BlobClientOptions` (retry, transport,
diagnostics). `PutAsync` requires a seekable stream and does not dispose the
caller's stream. `Overwrite = false` checks for an existing blob and sets
`IfNoneMatch = *` to prevent races, returning `Rejected` when it exists.
Blobs are streamed on read; the caller owns disposal of `BlobContent`.

`404` maps to `NotFound`, `409` (other than `BlobAlreadyExists`) to
`Unavailable`, other 4xx responses to `Rejected`, and 5xx or network failures
to `Unknown`. Caller-requested cancellation is rethrown.
