# Pantheon.Caching.Hybrid

Combines `ILocalCache` (L1) and `IExternalCache` (L2) as one `IDistributedCache`.
Reads check L1 first, then L2; an L2 hit is backfilled into L1 using the
remaining TTL reported by L2. Writes and refreshes go to L2 and then L1;
removals invalidate L1 and then L2.

The package depends only on the shared `Pantheon.Caching` contracts and does
not select or reference provider implementations. Register a local provider
and an external provider before `HybridCachingModule`. For example:

```shell
dotnet add package Pantheon.Caching.Hybrid
```

```csharp
using Pantheon;
using Pantheon.Caching.Hybrid;
using Pantheon.Caching.InMemory;
using Pantheon.Caching.Redis;
using Pantheon.DependencyInjection;
using Microsoft.Extensions.Caching.Distributed;

var builder = DependencyInjectionApplicationBuilder.CreateBuilder(args);
var application =
    new ModularApplication<DependencyInjectionApplication, DependencyInjectionApplicationBuilder>(builder);
application.AddModule(new InMemoryCachingModule());
application.AddModule<RedisCachingModule, RedisCachingFluentConfiguration>(
    configuration => configuration.UseConnectionString("localhost:6379"));
application.AddModule(new HybridCachingModule());

// Inject IDistributedCache to use the combined cache.
```
