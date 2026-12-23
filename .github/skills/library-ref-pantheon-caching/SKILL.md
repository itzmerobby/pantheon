---
name: library-ref-pantheon-caching
description: User's guide on using the Pantheon.Caching NuGet package. Use when working with Pantheon.Caching.
---

# Pantheon.Caching

`Pantheon.Caching` defines the cache-provider contracts used by Pantheon cache packages, built on .NET's `Microsoft.Extensions.Caching.Distributed.IDistributedCache`. It does not provide a cache store or replace the Microsoft caching abstractions. Targets `net10.0` and depends on `Microsoft.Extensions.Caching.Abstractions` `10.0.15`.

```shell
dotnet add package Pantheon.Caching
```

## Public API

Namespace `Pantheon.Caching`:

```csharp
public interface ILocalCache : IDistributedCache { }

public interface IExternalCache : IDistributedCache
{
    Task<TimeSpan?> GetTtlAsync(string key, CancellationToken cancellationToken = default);
}
```

- `ILocalCache` marks a process-local `IDistributedCache` implementation (L1). It adds no members beyond `IDistributedCache` (`Get`, `GetAsync`, `Set`, `SetAsync`, `Refresh`, `RefreshAsync`, `Remove`, `RemoveAsync`).
- `IExternalCache` marks an external cache (L2) and adds `GetTtlAsync`, which returns:
  - a positive `TimeSpan` — remaining lifetime when the entry expires;
  - `null` — the entry exists with no expiration;
  - `TimeSpan.Zero` — the key is absent or has expired.

No classes, DI registrations, configuration options, or error codes are defined in this package.

## Usage

Application code continues to depend on `IDistributedCache` and its standard `DistributedCacheEntryOptions`, regardless of provider:

```csharp
using Microsoft.Extensions.Caching.Distributed;

public sealed class ExampleService(IDistributedCache cache)
{
    public Task<byte[]?> ReadAsync(string key, CancellationToken token = default) =>
        cache.GetAsync(key, token);
}
```

When writing a custom provider for `Pantheon.Caching.Hybrid`, implement `ILocalCache` or `IExternalCache` from above; an `IExternalCache` implementation must provide all `IDistributedCache` members plus `GetTtlAsync`, returning a positive remaining lifetime, `null` for no expiration, or `TimeSpan.Zero` when absent/expired.

## Behavior and constraints

- The `GetTtlAsync` contract exists so a hybrid provider can copy an external entry into a local cache without extending its effective lifetime.
- Implementers must honor the three return-value meanings of `GetTtlAsync` (`positive`, `null`, `TimeSpan.Zero`); `HybridCache` treats a non-null TTL `<= TimeSpan.Zero` as "remove the local copy".
- This package only supplies interfaces; you need a provider package (or your own implementation) to actually store entries.

## Related packages

- `Pantheon.Caching.InMemory` — process-local `ILocalCache` provider.
- `Pantheon.Caching.Redis` — Redis-backed `IExternalCache` provider.
- `Pantheon.Caching.Hybrid` — composes an `ILocalCache` and an `IExternalCache` into one `IDistributedCache`.
