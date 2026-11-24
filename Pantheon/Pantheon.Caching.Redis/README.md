# Pantheon.Caching.Redis

Registers the .NET StackExchange.Redis `IDistributedCache` implementation as a
Pantheon module. The Redis connection string is required; an optional instance
name prefixes cache keys. The module also registers the provider as
`IExternalCache`, including its remaining-TTL query used by hybrid backfill.

```shell
dotnet add package Pantheon.Caching.Redis
```

```csharp
using Pantheon;
using Pantheon.Caching.Redis;
using Pantheon.DependencyInjection;
using Microsoft.Extensions.Caching.Distributed;

var builder = DependencyInjectionApplicationBuilder.CreateBuilder(args);
var application =
    new ModularApplication<DependencyInjectionApplication, DependencyInjectionApplicationBuilder>(builder);
application.AddModule<RedisCachingModule, RedisCachingFluentConfiguration>(
    configuration => configuration
        .UseConnectionString("localhost:6379")
        .UseInstanceName("my-app:"));
```

Inject and use the standard `IDistributedCache` API in services. Additional
`RedisCacheOptions` can be configured through `ConfigureOptions`.
