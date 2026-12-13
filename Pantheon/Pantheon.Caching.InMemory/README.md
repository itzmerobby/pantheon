# Pantheon.Caching.InMemory

`Pantheon.Caching.InMemory` registers the .NET distributed-memory cache as
both `ILocalCache` and `IDistributedCache` in a Pantheon application.

```shell
dotnet add package Pantheon.Caching.InMemory
```

## Register the provider

The module exposes Pantheon's interface-level module callbacks. This example
invokes them directly with the ASP.NET Core adapter:

```csharp
using Microsoft.Extensions.Caching.Distributed;
using Pantheon;
using Pantheon.AspNet;
using Pantheon.Caching.InMemory;

var builder = ModularWebApplicationBuilder.Create(args);
var module = new InMemoryCachingModule();
module.ConfigureBuilder(builder);

var app = builder.Build();
module.ConfigureApplication(app);
await app.RunAsync();
```

Inject `IDistributedCache` into application services and use its standard
`GetAsync`, `SetAsync`, `RefreshAsync`, and `RemoveAsync` methods. Set
expiration through `DistributedCacheEntryOptions`.

Entries live in the current process and are not shared across replicas or
preserved through process restarts. Use this provider for development,
single-process workloads, or as the L1 tier of
[`Pantheon.Caching.Hybrid`](../Pantheon.Caching.Hybrid/README.md).
`ConfigureBuilder` must run before the host is built. To register the module
inside `ModularApplication<TApplication, TBuilder>`, supply an adapter between
its interface-level module contract and your concrete application types.
