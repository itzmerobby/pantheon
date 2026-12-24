---
name: library-ref-pantheon-storage-composite
description: User's guide on using the Pantheon.Storage.Composite NuGet package. Use when working with Pantheon.Storage.Composite.
---

# Pantheon.Storage.Composite

`Pantheon.Storage.Composite` provides `CompositeStorageProvider` and its
dedicated module registering `IBlobStorage`. It targets `net10.0` and depends on
`Pantheon.Storage`, `Pantheon`, and `Microsoft.Extensions.Logging.Abstractions`
`10.0.15`.

```shell
dotnet add package Pantheon.Storage.Composite
```

## Public API

Namespace `Pantheon.Storage.Composite`:

```csharp
public sealed class CompositeStorageProvider : IBlobStorage
{
    public CompositeStorageProvider(
        IEnumerable<IStorageProvider> providers,
        ILogger<CompositeStorageProvider>? logger = null);
}

public sealed class CompositeStorageModule :
    IModule<IApplication, IApplicationBuilder<IApplication>>
{
    public Type[] Dependencies { get; }
    public void ConfigureBuilder(IApplicationBuilder<IApplication> builder);
    public void ConfigureApplication(IApplication app);
}
```

`CompositeStorageModule` declares `typeof(StorageModule)` as its dependency. Its
builder registration resolves providers by calling
`GetServices<IStorageProvider>()` and passes them to
`new CompositeStorageProvider(...)`, registering both `CompositeStorageProvider`
and `IBlobStorage` as scoped services. Call `ConfigureBuilder` after provider
modules have added their `IStorageProvider` registrations.

## Failover behavior

- Providers are tried in service registration order with the original key and
  options. `Succeeded` and `Rejected` stop processing; `NotFound`,
  `Unavailable`, and `Unknown` continue. For `ListAsync`, `NotFound` stops.
- If no providers are registered, results are `Unavailable` with detail
  `No storage providers configured`. Otherwise the last failure is returned.
- `PutAsync` captures the seekable stream's initial position and rewinds before
  each attempt. With more than one provider, a non-seekable stream returns
  `Rejected` with detail `A seekable stream is required for provider failover`.
- Intermediate `BlobContent` values from unsuccessful `TryGetAsync` attempts
  are disposed before the next provider is tried. The caller owns disposal of
  the successful `BlobContent`.

## Composition

```csharp
using Pantheon;
using Pantheon.AspNet;
using Pantheon.Storage;
using Pantheon.Storage.Composite;
using Pantheon.Storage.Local;

application.AddModule<StorageModule>();
application.AddModule<LocalStorageModule, LocalStorageFluentConfiguration>(
    configuration => configuration.UseRootDirectory("./uploads"));
application.AddModule<CompositeStorageModule>();
```
