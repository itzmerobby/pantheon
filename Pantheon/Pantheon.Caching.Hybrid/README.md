# Pantheon.Caching.Hybrid

`Pantheon.Caching.Hybrid` composes a local L1 cache and an external L2 cache
as one `IDistributedCache`. Reads check L1 before L2. An L2 hit is copied into
L1 with the remaining L2 lifetime, so backfilling does not intentionally
extend the entry's expiration. Writes and refreshes update L2 and then L1;
removals invalidate L1 and then L2.

```shell
dotnet add package Pantheon.Caching.Hybrid
dotnet add package Pantheon.Caching.InMemory
dotnet add package Pantheon.Caching.Redis
```

## Register both tiers before the hybrid module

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

Register an implementation of `ILocalCache` and an implementation of
`IExternalCache` before `HybridCachingModule`. The module validates these
service registrations during builder configuration and registers the hybrid
cache as the application's `IDistributedCache`. `ModularApplication` runs
builder callbacks in registration order, so add the local and external
providers before the hybrid module. The modules can be registered directly
with concrete application and builder types; no adapter is needed. Supply the
Redis connection through deployment configuration, not source control.

Hybrid reads depend on `IExternalCache.GetTtlAsync` to apply the remaining L2
TTL to L1. Entries without an expiration remain without a local expiration.
The cache does not provide cross-instance L1 invalidation; a local copy may
remain until its TTL expires after another process updates or removes the L2
entry.
