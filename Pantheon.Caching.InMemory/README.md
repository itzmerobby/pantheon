# Pantheon.Caching.InMemory

`Pantheon.Caching.InMemory` registers the .NET distributed-memory cache as
both `ILocalCache` and `IDistributedCache` in a Pantheon application.

```shell
dotnet add package Pantheon.Caching.InMemory
```

## Register the provider

The module can be registered directly with Pantheon's ASP.NET Core
`ModularApplication`:

```csharp
using Microsoft.Extensions.Caching.Distributed;
using Pantheon;
using Pantheon.AspNet;
using Pantheon.Caching.InMemory;

var builder = ModularWebApplication.CreateBuilder(args);
var application =
    new ModularApplication<ModularWebApplication, ModularWebApplicationBuilder>(builder);

application.AddModule(new InMemoryCachingModule());
await application.RunAsync();
```

Inject `IDistributedCache` into application services and use its standard
`GetAsync`, `SetAsync`, `RefreshAsync`, and `RemoveAsync` methods. Set
expiration through `DistributedCacheEntryOptions`.

Entries live in the current process and are not shared across replicas or
preserved through process restarts. Use this provider for development,
single-process workloads, or as the L1 tier of
[`Pantheon.Caching.Hybrid`](../Pantheon.Caching.Hybrid/README.md).
Pantheon's contravariant module contract lets `ModularApplication` register
this module directly with concrete application and builder types; no adapter
is needed.
