---
name: library-ref-pantheon-caching-hybrid
description: User's guide on using the Pantheon.Caching.Hybrid NuGet package. Use when working with Pantheon.Caching.Hybrid.
---

# Pantheon.Caching.Hybrid

`Pantheon.Caching.Hybrid` composes a local L1 cache (`ILocalCache`) and an external L2 cache (`IExternalCache`) into a single `IDistributedCache` with read-through backfill. Targets `net10.0`; depends on `Pantheon.Caching` and `Pantheon`. Typically installed together with both tier providers:

```shell
dotnet add package Pantheon.Caching.Hybrid
dotnet add package Pantheon.Caching.InMemory
dotnet add package Pantheon.Caching.Redis
```

## Public API

Namespace `Pantheon.Caching.Hybrid`:

```csharp
public sealed class HybridCache : IDistributedCache
{
    public HybridCache(ILocalCache localCache, IExternalCache externalCache);

    public byte[]? Get(string key);
    public Task<byte[]?> GetAsync(string key, CancellationToken token = default);
    public void Set(string key, byte[] value, DistributedCacheEntryOptions options);
    public Task SetAsync(string key, byte[] value, DistributedCacheEntryOptions options,
        CancellationToken token = default);
    public void Refresh(string key);
    public Task RefreshAsync(string key, CancellationToken token = default);
    public void Remove(string key);
    public Task RemoveAsync(string key, CancellationToken token = default);
}

public sealed class HybridCachingModule :
    IModule<IApplication, IApplicationBuilder<IApplication>>
{
    public Type[] Dependencies => [];
    public void ConfigureBuilder(IApplicationBuilder<IApplication> builder);
    public void ConfigureApplication(IApplication app);
}
```

- `HybridCache` constructor throws `ArgumentNullException` if either `localCache` or `externalCache` is `null`.
- `HybridCachingModule.ConfigureBuilder` throws `ArgumentNullException` for a `null` builder, validates that `ILocalCache` and `IExternalCache` are already registered in `builder.Services`, and registers `HybridCache` plus `IDistributedCache` (factory resolving `HybridCache`) as singletons.
- `ConfigureApplication` is a no-op; `Dependencies` is empty (the tier requirements are enforced by the service-registration check, not by `Dependencies`).

## Usage

Register both tiers before the hybrid module:

```csharp
using Microsoft.Extensions.Caching.Distributed;
using Pantheon;
using Pantheon.AspNet;
using Pantheon.Caching.Hybrid;
using Pantheon.Caching.InMemory;
using Pantheon.Caching.Redis;

var builder = ModularWebApplication.CreateBuilder(args);
var application =
    new ModularApplication<ModularWebApplication, ModularWebApplicationBuilder>(builder);

application.AddModule(new InMemoryCachingModule());
application.AddModule<RedisCachingModule, RedisCachingFluentConfiguration>(
    configuration => configuration.UseConnectionString(
        Environment.GetEnvironmentVariable("REDIS_CONNECTION_STRING")
        ?? throw new InvalidOperationException("Set REDIS_CONNECTION_STRING.")));
application.AddModule(new HybridCachingModule());
await application.RunAsync();
```

`HybridCache` can also be constructed directly with any `ILocalCache` and `IExternalCache` implementations.

## Behavior and constraints

- **Registration order is mandatory:** `ModularApplication` runs `ConfigureBuilder` in registration order. If `ILocalCache` or `IExternalCache` is missing when `HybridCachingModule` runs, startup throws `InvalidOperationException`: `"No cache registration for '<full type name>' was found. Register its provider before the hybrid cache module."`
- **Reads** check L1 first; on an L1 miss they read L2, then call `IExternalCache.GetTtlAsync` and copy the value into L1 with the remaining L2 lifetime via `DistributedCacheEntryOptions.AbsoluteExpirationRelativeToNow`. A `null` TTL produces empty options (no local expiration); a non-null TTL `<= TimeSpan.Zero` removes the local key instead. Synchronous `Get`/`Set`/`Refresh` call `GetTtlAsync(key).GetAwaiter().GetResult()` (sync-over-async).
- **Writes** (`Set`/`SetAsync`) update L2 first, query its TTL, then apply the same TTL to L1. **Refreshes** (`Refresh`/`RefreshAsync`) refresh L2 first and only update L1 if L1 already holds the key (using the refreshed L2 TTL). **Removals** (`Remove`/`RemoveAsync`) invalidate L1 first, then L2.
- **No cross-instance L1 invalidation:** when another process updates or removes the L2 entry, this process's local copy can remain until its TTL expires. Entries with no expiration stay without a local expiration.
- Correct TTL behavior depends on the external provider's `GetTtlAsync` implementation. Supply Redis credentials through deployment configuration, not source control. Modules can be registered directly with concrete application and builder types; no adapter is needed.

## Related packages

- `Pantheon.Caching` — defines `ILocalCache` and `IExternalCache` (including `GetTtlAsync`).
- `Pantheon.Caching.InMemory` — supplies `ILocalCache` (L1).
- `Pantheon.Caching.Redis` — supplies `IExternalCache` (L2).
