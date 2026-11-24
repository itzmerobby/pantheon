# Pantheon

Pantheon is a collection of .NET packages, each focused on a distinct purpose.
Packages can be used independently or combined into subsystems when their
responsibilities fit together. Rather than one all-in-one framework, Pantheon
provides small building blocks with explicit package dependencies.

## Packages

| Package | Purpose |
| --- | --- |
| [Pantheon.Common](Pantheon/Pantheon.Common/README.md) | Shared types used across Pantheon packages, including `PantheonPackageException`. It does not provide an application runtime. |
| [Pantheon](Pantheon/Pantheon/README.md) | Core abstractions and lifecycle for composing modular applications from modules, including Generic Host support. |
| [Pantheon.AspNet](Pantheon/Pantheon.AspNet/) | ASP.NET Core integration for building modular web applications. |
| [Pantheon.AspNet.Blazor](Pantheon/Pantheon.AspNet.Blazor/README.md) | Blazor component and rendering-mode integration for modular ASP.NET Core applications. |
| [Pantheon.Discovery](Pantheon/Pantheon.Discovery/README.md) | Assembly-based module discovery and dependency ordering for Pantheon. |
| [Pantheon.Data](Pantheon/Pantheon.Data/README.md) | Provider-neutral EF Core configuration shared by Pantheon database modules. |
| [Pantheon.Data.Sqlite](Pantheon/Pantheon.Data.Sqlite/README.md) | SQLite database module for Pantheon applications. |
| [Pantheon.Data.PostgreSQL](Pantheon/Pantheon.Data.PostgreSQL/README.md) | PostgreSQL database module for Pantheon applications. |
| [Pantheon.Caching](Pantheon/Pantheon.Caching/README.md) | .NET `IDistributedCache` abstractions for Pantheon cache providers. |
| [Pantheon.Caching.InMemory](Pantheon/Pantheon.Caching.InMemory/README.md) | In-memory `IDistributedCache` module for Pantheon applications. |
| [Pantheon.Caching.Redis](Pantheon/Pantheon.Caching.Redis/README.md) | Redis `IDistributedCache` module for Pantheon applications. |
| [Pantheon.Caching.Hybrid](Pantheon/Pantheon.Caching.Hybrid/README.md) | Hybrid in-memory and Redis cache with L2-to-L1 backfill. |
| [Pantheon.Logging](Pantheon/Pantheon.Logging/README.md) | Microsoft.Extensions.Logging configuration module. |
| [Pantheon.Logging.Sentry](Pantheon/Pantheon.Logging.Sentry/README.md) | Sentry logging and application monitoring integration. |

## Subsystems

Pantheon is a modular-application subsystem. The `Pantheon` package defines the
application, builder, and module abstractions. Choose an integration package
for the kind of application you are building: `Pantheon.AspNet` for ASP.NET Core,
or the Generic Host integration included in `Pantheon`. Add
`Pantheon.Discovery` when you want to find modules in assemblies and order them
by their declared dependencies; otherwise, register module instances directly.

These packages are separate NuGet packages, so an application can take only the
parts it needs. Integration packages depend on the abstractions they extend,
and shared Pantheon types are provided by `Pantheon.Common`.

`Pantheon.AspNet.Blazor` builds on `Pantheon.AspNet` to configure a root
Razor component and its static SSR, Interactive Server, WebAssembly, or Auto
rendering support.

## Data

Pantheon.Data provides provider-neutral EF Core configuration for Pantheon database modules. Add
`Pantheon.Data.Sqlite` or `Pantheon.Data.PostgreSQL` when you want a
Pantheon module to register a context with that database provider.
The provider packages configure EF Core; migrations, entity modeling, and
database access remain EF Core responsibilities.

## Caching

Pantheon.Caching builds on .NET's `IDistributedCache`; it does not introduce a
replacement cache API. Add `Pantheon.Caching.InMemory` for a process-local
cache or `Pantheon.Caching.Redis` for a Redis-backed distributed cache. Both
providers register through Pantheon modules and can be consumed through the
standard ASP.NET Core caching abstractions.
Add `Pantheon.Caching.Hybrid` to combine in-memory L1 and Redis L2 into one
`IDistributedCache` with TTL-aware backfill.

## Logging

Pantheon.Logging configures Microsoft.Extensions.Logging for Generic Host and
ASP.NET Core applications. Add a provider such as the console provider through
its `ILoggingBuilder` configuration callback. Pantheon.Logging.Sentry adds
Sentry logging and SDK initialization; ASP.NET Core applications also get
Sentry's request integration.

## Example

The following minimal web application composes Pantheon with its ASP.NET Core
integration:

```shell
dotnet add package Pantheon
dotnet add package Pantheon.AspNet
```

```csharp
using Pantheon;
using Pantheon.AspNet;
using Microsoft.AspNetCore.Builder;

var builder = ModularWebApplication.CreateBuilder(args);
var application =
    new ModularApplication<ModularWebApplication, ModularWebApplicationBuilder>(builder);

application.AddModule(new GreetingModule());
await application.RunAsync();

sealed class GreetingModule :
    IModule<ModularWebApplication, ModularWebApplicationBuilder>
{
    public Type[] Dependencies => [];

    public void ConfigureBuilder(ModularWebApplicationBuilder builder)
    {
    }

    public void ConfigureApplication(ModularWebApplication app)
    {
        app.MapGet("/", () => "Hello from Pantheon");
    }
}
```

Modules configure the application builder before it is built and the
application after it is built. The package READMEs above document installation
and usage for each integration.

## Contributing

Contributions should include focused tests for behavior changes and keep package
documentation current. The solution and test projects are in
`Pantheon/Pantheon.slnx`; build and test from the repository root with:

```shell
dotnet restore Pantheon/Pantheon.slnx
dotnet build Pantheon/Pantheon.slnx --no-restore
dotnet test Pantheon/Pantheon.slnx --no-build
```

The projects target .NET 10. Package projects and their READMEs live under
`Pantheon/`. Package grouping is maintained in
[`pantheon.config.json`](pantheon.config.json). To prepare a release, synchronize
all configured project versions and validate the publishing plan:

```shell
node version-sync.mjs <version>
node publish.mjs <version> --dry-run
```

Publishing without `--dry-run` pushes packages to NuGet.org and requires
`NUGET_API_KEY`.

## License

Packages are licensed under the MIT license.
