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

var builder = ModularWebApplicationBuilder.Create(args);
var module = new RedisCachingModule();

var connectionString =
    Environment.GetEnvironmentVariable("REDIS_CONNECTION_STRING")
    ?? throw new InvalidOperationException("Set REDIS_CONNECTION_STRING.");

module.FluentConfiguration
    .UseConnectionString(connectionString)
    .UseInstanceName("my-app:");
module.ConfigureBuilder(builder);

var app = builder.Build();
module.ConfigureApplication(app);
await app.RunAsync();
```

Use `ConfigureOptions` to configure additional `RedisCacheOptions`. Inject
`IDistributedCache` and use the standard .NET distributed-cache methods and
entry expiration options. Keep Redis credentials outside source control.

This provider is suitable for sharing cache entries between application
instances. Redis availability, persistence, eviction, and network security
are managed by your Redis deployment. `ConfigureBuilder` must run before the
host is built. To register the module inside
`ModularApplication<TApplication, TBuilder>`, supply an adapter between its
interface-level module contract and your concrete application types.
