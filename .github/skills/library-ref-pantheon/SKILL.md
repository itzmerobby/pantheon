---
name: library-ref-pantheon
description: User's guide on using the Pantheon NuGet package. Use when working with Pantheon.
---

# Pantheon

Pantheon provides the core contracts for composing an application from independent modules. A module can register services before the application is built (`ConfigureBuilder`), then configure middleware, routes, or other application behavior after the build (`ConfigureApplication`). The package supplies abstractions and the composition pipeline only — it does not include a concrete Generic Host builder. Install with:

```shell
dotnet add package Pantheon
```

Requires .NET 10 (`net10.0`). Depends on `Pantheon.Common` and `Microsoft.Extensions.Hosting` (10.0.15). For ASP.NET Core, install `Pantheon.AspNet` instead/additionally; for another host, implement `IApplication` and `IApplicationBuilder<TApplication>` for that host.

## Public API

All types are in namespace `Pantheon`.

```csharp
public interface IApplication : IHost
{
    public void Run();
    public Task RunAsync(CancellationToken cancellationToken = default);
}

public interface IApplicationBuilder<T>
    where T : class, IApplication
{
    IServiceCollection Services { get; }
    public T Build();
}

public interface IModule<in TApplication, in TBuilder>
    where TApplication : class, IApplication
    where TBuilder : IApplicationBuilder<TApplication>
{
    public Type[] Dependencies { get; }
    public void ConfigureBuilder(TBuilder builder);
    public void ConfigureApplication(TApplication app);
}

public interface IConfigurableModule<in TApplication, in TBuilder, TFluentConfiguration>
    : IModule<TApplication, TBuilder>
    where TApplication : class, IApplication
    where TBuilder : IApplicationBuilder<TApplication>
{
    TFluentConfiguration FluentConfiguration { get; }
}

public interface IModuleConfiguration<TFluentConfiguration>
{
    public void Configure(TFluentConfiguration fluentConfiguration);
}

public sealed class InlineModule<TApplication, TBuilder> : IModule<TApplication, TBuilder>
    where TApplication : class, IApplication
    where TBuilder : IApplicationBuilder<TApplication>
{
    public InlineModule(
        Action<TBuilder>? configureBuilder = null,
        Action<TApplication>? configureApplication = null,
        IEnumerable<Type>? dependencies = null);

    public Type[] Dependencies => [.. dependencies];
    public void ConfigureBuilder(TBuilder builder);
    public void ConfigureApplication(TApplication app);
}

public sealed class ModularApplication<TApplication, TBuilder>
    where TApplication : class, IApplication
    where TBuilder : IApplicationBuilder<TApplication>
{
    public ModularApplication(TBuilder builder);

    public ModularApplication<TApplication, TBuilder> AddModule(IModule<TApplication, TBuilder> module);
    public ModularApplication<TApplication, TBuilder> AddModule<TModule>()
        where TModule : class, IModule<TApplication, TBuilder>, new();
    public ModularApplication<TApplication, TBuilder> AddModule<TModule, TFluentConfiguration>(
        Action<TFluentConfiguration> configure)
        where TModule : class, IConfigurableModule<TApplication, TBuilder, TFluentConfiguration>, new();
    public ModularApplication<TApplication, TBuilder> AddModule<TModule, TFluentConfiguration>(
        Func<TModule> moduleFactory,
        Action<TFluentConfiguration> configure)
        where TModule : class, IConfigurableModule<TApplication, TBuilder, TFluentConfiguration>;

    public void Run();
    public Task RunAsync(CancellationToken cancellationToken = default);
}
```

`IModuleConfiguration<TFluentConfiguration>` defines a convention for configuring a module's fluent configuration object, but nothing in `Pantheon` invokes it automatically — modules or host adapters must apply it themselves. `TFluentConfiguration` on `IConfigurableModule` is unconstrained.

`ModularApplication` error codes (`Pantheon.Common.PantheonPackageException.Code`):

| Code | Condition |
| --- | --- |
| `PANTHEONMOD000001` | `Run`/`RunAsync` called a second time on the same instance |
| `PANTHEONMOD000002` | No modules registered |
| `PANTHEONMOD000003` | A declared dependency type is not registered |
| `PANTHEONMOD000004` | Guard: `ConfigureApplication` invoked before the application was built (unreachable via normal `Run`/`RunAsync`) |
| `PANTHEONMOD000005` | `module.Dependencies` threw; original exception is `InnerException` |
| `PANTHEONMOD000006` | `module.Dependencies` returned `null` |
| `PANTHEONMOD000007` | `module.Dependencies` contained a `null` entry |
| `PANTHEONMOD000008` | `module.ConfigureBuilder` threw; original exception is `InnerException` |
| `PANTHEONMOD000009` | `module.ConfigureApplication` threw; original exception is `InnerException` |
| `PANTHEONMOD000010` | `builder.Build()` threw; original exception is `InnerException` |
| `PANTHEONMOD000011` | `application.Run()` threw; original exception is `InnerException` |
| `PANTHEONMOD000012` | `application.RunAsync()` threw a non-cancellation exception; original exception is `InnerException` |
| `PANTHEONMOD000013` | `ModularApplication` constructor received a `null` builder |
| `PANTHEONMOD000014` | `AddModule` received a `null` module |
| `PANTHEONMOD000019` | Configurable `AddModule` received a `null` `moduleFactory` |
| `PANTHEONMOD000020` | Configurable `AddModule` received a `null` `configure` callback |
| `PANTHEONMOD000021` | `moduleFactory` threw; original exception is `InnerException` |
| `PANTHEONMOD000022` | `moduleFactory` returned `null` |
| `PANTHEONMOD000023` | `module.FluentConfiguration` threw; original exception is `InnerException` |
| `PANTHEONMOD000024` | `module.FluentConfiguration` returned `null` |
| `PANTHEONMOD000025` | The `configure` callback threw; original exception is `InnerException` |

## Usage

Register a module instance directly (host types `MyApplication`/`MyApplicationBuilder` come from your adapter, not Pantheon):

```csharp
using Pantheon;

sealed class GreetingModule :
    IModule<MyApplication, MyApplicationBuilder>
{
    public Type[] Dependencies => [];

    public void ConfigureBuilder(MyApplicationBuilder builder)
    {
        builder.Services.AddSingleton<GreetingService>();
    }

    public void ConfigureApplication(MyApplication app)
    {
        app.MapGreetingEndpoint();
    }
}

application.AddModule(new GreetingModule());
```

Use the generic overloads for a configurable module, with a factory when the module needs constructor dependencies:

```csharp
application.AddModule<CacheModule, CacheConfiguration>(
    configuration => configuration.SetCapacity(500));

application.AddModule<CacheModule, CacheConfiguration>(
    () => new CacheModule(cacheBackend),
    configuration => configuration.SetCapacity(500));
```

For small modules, use `InlineModule` (omitted callbacks do nothing; omitted dependencies default to empty):

```csharp
application.AddModule(new InlineModule<MyApplication, MyApplicationBuilder>(
    configureBuilder: builder => builder.Services.AddSingleton<GreetingService>(),
    configureApplication: app => app.MapGreetingEndpoint(),
    dependencies: [typeof(OtherModule)]));
```

## Behavior and constraints

- **Startup order:** on `Run`/`RunAsync`: (1) pre-run checks — single-run, has modules, dependency validation; (2) every module's `ConfigureBuilder` in registration order; (3) `builder.Build()`; (4) every module's `ConfigureApplication` in registration order; (5) `application.Run()` or `application.RunAsync(cancellationToken)`.
- **Dependencies are exact concrete module types:** validation builds a `HashSet<Type>` from `module.GetType()` of registered modules. Declaring an interface, base class, or unregistered concrete type fails with `PANTHEONMOD000003`. Missing dependencies are never auto-added and modules are never reordered — register dependencies explicitly and before dependents so callbacks run in the desired order. Validation happens at `Run`/`RunAsync`, not at `AddModule`.
- **Single use:** a `ModularApplication` instance can be run only once (`PANTHEONMOD000001`); create a new instance to run again.
- **Errors:** composition/lifecycle failures throw `PantheonPackageException` with a stable `Code`; exceptions from module callbacks, factories, `Build()`, or the host are preserved as `InnerException`. `OperationCanceledException` from `RunAsync` is rethrown unchanged (not wrapped). `RunAsync` accepts and propagates a `CancellationToken`.
- **DI lifetimes:** Pantheon registers no services into `IServiceCollection` itself and does not put modules in DI. Modules are plain instances you construct or produce via `AddModule`'s factory; any service lifetimes are chosen by the module's `ConfigureBuilder`.
- `InlineModule.Dependencies` returns a fresh array copy of the supplied dependencies on each access.

## Related packages

- `Pantheon.AspNet` — adapts ASP.NET Core `WebApplication`/`WebApplicationBuilder`.
- `Pantheon.Discovery` — discovers and orders modules from assemblies.
- `Pantheon.Common` — defines the shared `PantheonPackageException` type (referenced transitively).
