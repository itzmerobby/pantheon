---
name: library-ref-pantheon-caching-in-memory
description: User's guide on using the Pantheon.Caching.InMemory NuGet package. Use when working with Pantheon.Caching.InMemory.
---

# Pantheon.Caching.InMemory

`Pantheon.Caching.InMemory` registers the .NET distributed-memory cache (`MemoryDistributedCache`) as both `ILocalCache` and `IDistributedCache` in a Pantheon application. Targets `net10.0`; depends on `Pantheon.Caching`, `Pantheon`, and `Microsoft.Extensions.Caching.Memory` `10.0.15`.

```shell
dotnet add package Pantheon.Caching.InMemory
```

## Public API

Namespace `Pantheon.Caching.InMemory` — the only public type:

```csharp
public sealed class InMemoryCachingModule :
    IModule<IApplication, IApplicationBuilder<IApplication>>
{
    public Type[] Dependencies => [];
    public void ConfigureBuilder(IApplicationBuilder<IApplication> builder);
    public void ConfigureApplication(IApplication app);
}
```

- `ConfigureBuilder` throws `ArgumentNullException` if `builder` is `null`. It calls `AddDistributedMemoryCache()`, removes any existing `IDistributedCache` service descriptor whose `ImplementationType` is `MemoryDistributedCache`, and registers:
  - `MemoryDistributedCache` as a singleton;
  - `ILocalCache` -> internal `InMemoryLocalCache` as a singleton (wraps `MemoryDistributedCache` and forwards all `IDistributedCache` methods);
  - `IDistributedCache` as a singleton factory resolving `ILocalCache`.
- `ConfigureApplication` is a no-op.
- No configuration options or custom error codes; `Dependencies` is empty.

## Usage

Register the module with Pantheon's ASP.NET Core `ModularApplication`:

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

Inject `IDistributedCache` into application services and use its standard `GetAsync`, `SetAsync`, `RefreshAsync`, and `RemoveAsync` methods; configure expiration with `DistributedCacheEntryOptions`.

## Behavior and constraints

- Entries live only in the current process: they are not shared across replicas and are lost on process restart. Use for development, single-process workloads, or as the L1 tier of `Pantheon.Caching.Hybrid`.
- All cache registrations are singletons; injecting `IDistributedCache` or `ILocalCache` resolves the same per-process cache instance.
- A previously registered framework `IDistributedCache` descriptor pointing directly at `MemoryDistributedCache` is removed to avoid overriding the `ILocalCache`-backed registration.
- `IModule<in TApplication, in TBuilder>` is contravariant, so `ModularApplication` can register this module directly with concrete application and builder types; no adapter is needed.

## Related packages

- `Pantheon.Caching` — defines `ILocalCache` / `IExternalCache`.
- `Pantheon.Caching.Hybrid` — uses this provider as its L1 tier alongside an external L2 provider.
