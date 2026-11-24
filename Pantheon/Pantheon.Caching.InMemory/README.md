# Pantheon.Caching.InMemory

Registers the .NET in-memory `IDistributedCache` implementation as a Pantheon
module. This is useful for local development and single-process deployments;
each application instance has an independent cache. The module also registers
the provider as `ILocalCache`.

```shell
dotnet add package Pantheon.Caching.InMemory
```

```csharp
using Pantheon;
using Pantheon.Caching.InMemory;
using Pantheon.DependencyInjection;
using Microsoft.Extensions.Caching.Distributed;

var builder = DependencyInjectionApplicationBuilder.CreateBuilder(args);
var application =
    new ModularApplication<DependencyInjectionApplication, DependencyInjectionApplicationBuilder>(builder);
application.AddModule(new InMemoryCachingModule());
```

Inject and use the standard `IDistributedCache` API in services.
