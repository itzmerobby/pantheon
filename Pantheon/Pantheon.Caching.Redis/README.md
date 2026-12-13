# Pantheon.Caching.Redis

`Pantheon.Caching.Redis` registers the StackExchange.Redis-backed
`IDistributedCache` as both `IExternalCache` and `IDistributedCache`.
`IExternalCache` also exposes remaining entry lifetime for the hybrid cache.

```shell
dotnet add package Pantheon.Caching.Redis
```

## Configure Redis

The connection string is required. `UseInstanceName` optionally prefixes
cache keys, which is useful when an application shares a Redis database with
other applications:

```csharp
using Microsoft.Extensions.Caching.Distributed;
using Pantheon;
using Pantheon.AspNet;
using Pantheon.Caching.Redis;

var builder = ModularWebApplication.CreateBuilder(args);
var connectionString =
    Environment.GetEnvironmentVariable("REDIS_CONNECTION_STRING")
    ?? throw new InvalidOperationException("Set REDIS_CONNECTION_STRING.");

var application =
    new ModularApplication<ModularWebApplication, ModularWebApplicationBuilder>(builder);
application.AddModule<RedisCachingModule, RedisCachingFluentConfiguration>(
    configuration => configuration
        .UseConnectionString(connectionString)
        .UseInstanceName("my-app:"));
await application.RunAsync();
```

Use `ConfigureOptions` to configure additional `RedisCacheOptions`. Inject
`IDistributedCache` and use the standard .NET distributed-cache methods and
entry expiration options. Keep Redis credentials outside source control.

This provider is suitable for sharing cache entries between application
instances. Redis availability, persistence, eviction, and network security
are managed by your Redis deployment. The module's contravariant contract
allows `ModularApplication` to register it with concrete application and
builder types; no adapter is needed.
