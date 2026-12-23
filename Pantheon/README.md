# Pantheon

Pantheon provides the core contracts for composing an application from
independent modules. A module can register services before the application is
built, then configure middleware, routes, or other application behavior after
the build.

```shell
dotnet add package Pantheon
```

The package supplies the abstractions and composition pipeline; it does not
include a concrete Generic Host application builder. For ASP.NET Core, install
[`Pantheon.AspNet`](../Pantheon.AspNet/README.md), which adapts the built-in
`WebApplication` types. For another host, implement `IApplication` and
`IApplicationBuilder<TApplication>` for that host.

## Application lifecycle

`IApplication` extends `IHost`. A builder implements
`IApplicationBuilder<TApplication>` and exposes the `IServiceCollection` used
to configure services. Each `IModule<TApplication, TBuilder>` has two phases:

1. `ConfigureBuilder` runs before `Build`, for service and options
   registrations.
2. `ConfigureApplication` runs after `Build`, for middleware, routes, and
   other setup that requires the built application.

`ModularApplication<TApplication, TBuilder>` runs all registered modules in
registration order in both phases. It validates that at least one module is
registered and that every declared dependency type is also registered. It does
not add missing dependencies or reorder modules. Register dependencies
explicitly and in the order you want their configuration callbacks to run.
Each modular application instance can be run only once.

## Registering modules

Register a module instance directly:

```csharp
application.AddModule(new GreetingModule());
```

The following module shape works with any matching application and builder
implementation:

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
```

`MyApplication` and `MyApplicationBuilder` above are the host types supplied by
your adapter; they are illustrative names, not Pantheon types.

For a module implementing `IConfigurableModule<TApplication, TBuilder,
TConfiguration>`, use the generic registration overload:

```csharp
application.AddModule<CacheModule, CacheConfiguration>(
    configuration => configuration.SetCapacity(500));
```

If the module needs constructor dependencies, provide a factory:

```csharp
application.AddModule<CacheModule, CacheConfiguration>(
    () => new CacheModule(cacheBackend),
    configuration => configuration.SetCapacity(500));
```

For small modules, use `InlineModule<TApplication, TBuilder>` to supply lifecycle
callbacks and optional dependencies without defining a separate class:

```csharp
application.AddModule(new InlineModule<MyApplication, MyApplicationBuilder>(
    configureBuilder: builder => builder.Services.AddSingleton<GreetingService>(),
    configureApplication: app => app.MapGreetingEndpoint(),
    dependencies: [typeof(OtherModule)]));
```

Omitted callbacks do nothing, and omitted dependencies default to an empty list.
Inline modules participate in registration order and dependency validation like
any other module.

`RunAsync` accepts a cancellation token and propagates cancellation. Other
failures detected by Pantheon's composition pipeline are reported as
`PantheonPackageException`; inspect its `Code` property for a stable
identifier. Exceptions thrown by module callbacks or the host are preserved
as the inner exception.

## Related packages

- [`Pantheon.AspNet`](../Pantheon.AspNet/README.md) adapts ASP.NET Core.
- [`Pantheon.Discovery`](../Pantheon.Discovery/README.md) discovers and orders
  modules from assemblies.
- [`Pantheon.Common`](../Pantheon.Common/README.md) contains the shared
  `PantheonPackageException` type.
