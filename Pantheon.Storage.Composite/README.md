# Pantheon.Storage.Composite

`Pantheon.Storage.Composite` provides `CompositeStorageProvider` and its
dedicated `CompositeStorageModule`, which discovers registered
`IStorageProvider` services by calling `GetServices<IStorageProvider>()` and
passes them to the composite provider.

```shell
dotnet add package Pantheon.Storage.Composite
```

Register `StorageModule`, the desired provider modules, and
`CompositeStorageModule`:

```csharp
using Pantheon;
using Pantheon.AspNet;
using Pantheon.Storage;
using Pantheon.Storage.Composite;
using Pantheon.Storage.Local;
using Pantheon.Storage.S3;

var builder = ModularWebApplication.CreateBuilder(args);
var application =
    new ModularApplication<ModularWebApplication, ModularWebApplicationBuilder>(builder);

application.AddModule<StorageModule>();
application.AddModule<S3StorageModule, S3StorageFluentConfiguration>(
    configuration => configuration.AddBucket(
        Environment.GetEnvironmentVariable("S3_BUCKET")!,
        Environment.GetEnvironmentVariable("S3_REGION")!));
application.AddModule<LocalStorageModule, LocalStorageFluentConfiguration>(
    configuration => configuration.UseRootDirectory("./uploads"));
application.AddModule<CompositeStorageModule>();

await application.RunAsync();
```

Inject `IBlobStorage` (or `CompositeStorageProvider`) to read and write blobs.
Providers are discovered in service registration order. `Succeeded` and
`Rejected` stop processing; `NotFound`, `Unavailable`, and `Unknown` continue to
the next provider (`NotFound` stops for `ListAsync`). Writes go to the first
healthy provider, not to all providers. When more than one provider is
registered, `PutAsync` requires a seekable stream so it can rewind for failover;
otherwise it returns `Rejected` with detail
`A seekable stream is required for provider failover`. With no providers
registered, results are `Unavailable` with detail
`No storage providers configured`.

`CompositeStorageModule` declares `typeof(StorageModule)` as its dependency.
