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
using Microsoft.Extensions.DependencyInjection;
using Pantheon;
using Pantheon.AspNet;
using Pantheon.Caching.Hybrid;
using Pantheon.Caching.InMemory;
using Pantheon.Caching.Redis;

var builder = ModularWebApplicationBuilder.Create(args);
var inMemory = new InMemoryCachingModule();
var redis = new RedisCachingModule();
redis.FluentConfiguration.UseConnectionString(
    Environment.GetEnvironmentVariable("REDIS_CONNECTION_STRING")
    ?? throw new InvalidOperationException("Set REDIS_CONNECTION_STRING."));
var hybrid = new HybridCachingModule();
IModule<IApplication, IApplicationBuilder<IApplication>>[] modules =
    [inMemory, redis, hybrid];

foreach (var module in modules)
{
    module.ConfigureBuilder(builder);
}

var app = builder.Build();
foreach (var module in modules)
{
    module.ConfigureApplication(app);
}

await app.RunAsync();
```

Register an implementation of `ILocalCache` and an implementation of
`IExternalCache` before `HybridCachingModule`. The module validates these
service registrations during builder configuration and registers the hybrid
cache as the application's `IDistributedCache`. The example manually runs the
module callbacks in registration order. A `ModularApplication` with concrete
generic types needs an adapter between these interface-level module contracts
and your concrete application types. Supply the Redis connection through
deployment configuration, not source control.

Hybrid reads depend on `IExternalCache.GetTtlAsync` to apply the remaining L2
TTL to L1. Entries without an expiration remain without a local expiration.
The cache does not provide cross-instance L1 invalidation; a local copy may
remain until its TTL expires after another process updates or removes the L2
entry.
