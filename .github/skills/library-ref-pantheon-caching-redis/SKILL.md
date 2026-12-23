---
name: library-ref-pantheon-caching-redis
description: User's guide on using the Pantheon.Caching.Redis NuGet package. Use when working with Pantheon.Caching.Redis.
---

# Pantheon.Caching.Redis

`Pantheon.Caching.Redis` registers the StackExchange.Redis-backed `IDistributedCache` as both `IExternalCache` and `IDistributedCache` in a Pantheon application, adding remaining-entry-lifetime support for the hybrid cache. Targets `net10.0`; depends on `Pantheon.Caching`, `Pantheon`, `Microsoft.Extensions.Caching.StackExchangeRedis` `10.0.15`, and `StackExchange.Redis` `2.7.27`.

```shell
dotnet add package Pantheon.Caching.Redis
```

## Public API

Namespace `Pantheon.Caching.Redis`:

```csharp
public sealed class RedisCachingFluentConfiguration
{
    public string? ConnectionString { get; private set; }              // default: null
    public string? InstanceName { get; private set; }                  // default: null
    public Action<RedisCacheOptions>? OptionsConfiguration { get; private set; } // default: null

    public RedisCachingFluentConfiguration UseConnectionString(string connectionString);
    public RedisCachingFluentConfiguration UseInstanceName(string instanceName);
    public RedisCachingFluentConfiguration ConfigureOptions(Action<RedisCacheOptions> configureOptions);
}

public sealed class RedisCachingModule :
    IConfigurableModule<
        IApplication,
        IApplicationBuilder<IApplication>,
        RedisCachingFluentConfiguration>
{
    public RedisCachingFluentConfiguration FluentConfiguration { get; } = new();
    public Type[] Dependencies => [];
    public void ConfigureBuilder(IApplicationBuilder<IApplication> builder);
    public void ConfigureApplication(IApplication app);
}
```

Fluent validation (all methods return `this`):
- `UseConnectionString` — `ArgumentException.ThrowIfNullOrWhiteSpace(connectionString)`.
- `UseInstanceName` — `ArgumentException.ThrowIfNullOrWhiteSpace(instanceName)`; value prefixes cache keys.
- `ConfigureOptions` — `ArgumentNullException.ThrowIfNull(configureOptions)`; callbacks are appended (`+=`), so it may be called multiple times and all are invoked after `Configuration` and `InstanceName` are set.

`ConfigureBuilder` throws `ArgumentNullException` for a `null` builder and `InvalidOperationException("A connection string was not configured for the Redis distributed cache.")` when `ConnectionString` was not set. It calls `AddStackExchangeRedisCache`, removes any existing `IDistributedCache` descriptor whose `ImplementationType` is `RedisCache`, then registers singletons: `RedisCache`, `IExternalCache` -> internal `RedisExternalCache`, and `IDistributedCache` via `services.GetRequiredService<IExternalCache>()`. `ConfigureApplication` is a no-op; `Dependencies` is empty.

Inherited/exposed `IExternalCache` members: `Get`, `GetAsync`, `Set`, `SetAsync`, `Refresh`, `RefreshAsync`, `Remove`, `RemoveAsync`, plus `Task<TimeSpan?> GetTtlAsync(string key, CancellationToken cancellationToken = default)`.

## Usage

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

Use `ConfigureOptions` for additional `RedisCacheOptions`, then inject `IDistributedCache` and use the standard .NET distributed-cache methods and expiration options.

## Behavior and constraints

- A connection string is required at builder configuration time; keep Redis credentials outside source control (e.g. environment variables / deployment configuration).
- `UseInstanceName` prefixes keys (`instanceName + key`), useful when sharing a Redis database between applications. TTL lookups apply the same prefix.
- `GetTtlAsync` honors cancellation, calls `KeyTimeToLiveAsync`, and falls back to `KeyExistsAsync`: returns the remaining positive lifetime, `null` if the key exists with no expiration, or `TimeSpan.Zero` if absent/expired. It lazily creates its own `IConnectionMultiplexer` from `RedisCacheOptions.ConfigurationOptions` or `ConfigurationOptions.Parse(options.Configuration)` (throwing `InvalidOperationException("A Redis connection configuration is required to read cache entry TTL.")` if neither is available), and disposes that multiplexer on service disposal only if it was created.
- Cache registrations are singletons; availability, persistence, eviction, and network security are managed by your Redis deployment.
- `IConfigurableModule` / `IModule` are contravariant in the application and builder types, so `ModularApplication` can register this module directly with concrete types; no adapter is needed.

## Related packages

- `Pantheon.Caching` — defines `IExternalCache` and its `GetTtlAsync` contract.
- `Pantheon.Caching.Hybrid` — composes this L2 provider with an `ILocalCache` L1 provider.
- `Pantheon.Caching.InMemory` — typical local L1 tier for a hybrid setup.
