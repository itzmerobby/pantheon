# Pantheon.Caching

Pantheon.Caching uses the .NET `Microsoft.Extensions.Caching` abstractions
directly. It does not define a replacement cache API. Install this package to
consume `IDistributedCache`; install a provider package to register an
implementation in a Pantheon application.

Providers can also implement `ILocalCache` or `IExternalCache`. External cache
implementations expose `GetTtlAsync` so a hybrid cache can preserve an entry's
remaining lifetime when backfilling the local tier.

```shell
dotnet add package Pantheon.Caching
```

See [Pantheon.Caching.InMemory](../Pantheon.Caching.InMemory/README.md) and
[Pantheon.Caching.Redis](../Pantheon.Caching.Redis/README.md) for provider
modules.
