# Pantheon.Caching

`Pantheon.Caching` exposes cache-provider contracts based on the .NET
`IDistributedCache` API. It does not provide a cache store or replace the
Microsoft caching abstractions.

```shell
dotnet add package Pantheon.Caching
```

## Provider contracts

`ILocalCache` marks a process-local `IDistributedCache` implementation.
`IExternalCache` marks an external cache and adds
`GetTtlAsync(key, cancellationToken)`. Its result is:

- a positive remaining lifetime when the entry expires;
- `null` when the entry has no expiration;
- zero when the key is absent or has expired.

The TTL contract lets a hybrid provider copy an external entry into a local
cache without extending its effective lifetime. These contracts are useful
when implementing a custom provider or composing one with
[`Pantheon.Caching.Hybrid`](../Pantheon.Caching.Hybrid/README.md).

## Choose a provider

- [`Pantheon.Caching.InMemory`](../Pantheon.Caching.InMemory/README.md) is a
  process-local cache; instances do not share entries.
- [`Pantheon.Caching.Redis`](../Pantheon.Caching.Redis/README.md) stores
  entries in Redis and implements `IExternalCache`.
- [`Pantheon.Caching.Hybrid`](../Pantheon.Caching.Hybrid/README.md) combines
  one local and one external provider.

Application code can continue to consume `IDistributedCache` and its standard
entry expiration options regardless of provider.
