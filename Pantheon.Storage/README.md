# Pantheon.Storage

`Pantheon.Storage` defines provider-neutral blob storage contracts,
`StorageModule`, key validation, and an in-memory provider for tests and local
development. Register `Pantheon.Storage.Composite` to compose providers into
`IBlobStorage`.

```shell
dotnet add package Pantheon.Storage
```

Register `StorageModule` before one or more provider modules, and register
`CompositeStorageModule` from `Pantheon.Storage.Composite` to expose
`IBlobStorage`:

```csharp
using Pantheon;
using Pantheon.AspNet;
using Pantheon.Storage;
using Pantheon.Storage.Composite;
using Pantheon.Storage.Local;

var builder = ModularWebApplication.CreateBuilder(args);
var application =
    new ModularApplication<ModularWebApplication, ModularWebApplicationBuilder>(builder);

application.AddModule<StorageModule>();
application.AddModule<LocalStorageModule, LocalStorageFluentConfiguration>(
    configuration => configuration.UseRootDirectory("./uploads"));
application.AddModule<CompositeStorageModule>();

await application.RunAsync();
```

Inject `IBlobStorage` to read and write blobs:

```csharp
using Pantheon.Storage;

public sealed class AvatarService(IBlobStorage storage)
{
    public Task<BlobResult> SaveAsync(string key, Stream content, CancellationToken cancellationToken = default) =>
        storage.PutAsync(key, content, new BlobPutOptions(ContentType: "image/png"), cancellationToken);

    public async Task<byte[]?> LoadAsync(string key, CancellationToken cancellationToken = default)
    {
        var result = await storage.TryGetAsync(key, cancellationToken);
        if (!result.IsSuccess || result.Value is null)
        {
            return null;
        }

        await using (result.Value)
        {
            using var buffer = new MemoryStream();
            await result.Value.Content.CopyToAsync(buffer, cancellationToken);
            return buffer.ToArray();
        }
    }
}
```

`PutAsync`, `TryGetAsync`, `GetMetadataAsync`, `DeleteAsync`, and `ListAsync`
return `BlobResult` or `BlobResult<T>` with a `BlobStatus` of `Succeeded`,
`NotFound`, `Rejected`, `Unavailable`, or `Unknown`. `TryGetAsync` returns a
`BlobContent` whose `Stream` the caller must dispose.

`CompositeStorageModule` discovers `IStorageProvider` services and exposes
`IBlobStorage`. Providers are tried in registration order; `Succeeded` and
`Rejected` stop processing, while `NotFound`, `Unavailable`, and `Unknown`
continue to the next provider. Writes go to the first healthy provider, not to
all providers. With no providers registered, results are `Unavailable` with
detail `No storage providers configured`.

Keys must be non-empty, at most 1024 characters, `/` separated, with no empty,
`.` or `..` segments, backslashes, or control characters. Invalid keys and
null content throw `ArgumentException` or `ArgumentNullException`. List
prefixes may end with `/`. Caller-requested cancellation is rethrown.

`FakeStorageProvider` records operations and blobs in memory. It supports
`EnqueueResult`, `ResultFactory`, and `DefaultResult` for simulating failures.

## Provider packages

- `Pantheon.Storage.Composite` — composite blob storage provider and `IBlobStorage` module.
- `Pantheon.Storage.Local` — local filesystem provider.
- `Pantheon.Storage.S3` — S3-compatible provider (AWS S3, MinIO, Cloudflare R2).
- `Pantheon.Storage.AzureBlob` — Azure Blob Storage provider.
