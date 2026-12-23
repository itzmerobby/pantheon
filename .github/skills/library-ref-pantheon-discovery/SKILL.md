---
name: library-ref-pantheon-discovery
description: User's guide on using the Pantheon.Discovery NuGet package. Use when working with Pantheon.Discovery.
---

# Pantheon.Discovery

Finds Pantheon modules in assemblies, orders them by their declared `Dependencies`, and registers them with a `ModularApplication<TApplication, TBuilder>`. Targets .NET 10 and depends on `Pantheon` and `Pantheon.Common`.

```shell
dotnet add package Pantheon.Discovery
```

## Public API

All public types are in namespace `Pantheon.Discovery`. Generic constraints on every method below: `where TApplication : class, IApplication` and `where TBuilder : IApplicationBuilder<TApplication>` (from `Pantheon`).

```csharp
public static class ModuleDiscovery
{
    public static IReadOnlyList<IModule<TApplication, TBuilder>> DiscoverModules<TApplication, TBuilder>(
        IEnumerable<Assembly> assemblies,
        Func<Type, IModule<TApplication, TBuilder>>? moduleFactory = null,
        Assembly? configurationAssembly = null);
}

public static class ModuleDependencySorter
{
    public static IReadOnlyList<IModule<TApplication, TBuilder>> SortModules<TApplication, TBuilder>(
        IEnumerable<IModule<TApplication, TBuilder>> modules);
}

public static class ModuleRegistration
{
    public static ModularApplication<TApplication, TBuilder> AddModulesFromAssemblies<TApplication, TBuilder>(
        this ModularApplication<TApplication, TBuilder> application,
        IEnumerable<Assembly> assemblies,
        Func<Type, IModule<TApplication, TBuilder>>? moduleFactory = null);
}
```

`AddModulesFromAssemblies` performs all three stages: discover, sort, register (`application.AddModule(module)` in sorted order), and returns the same application instance.

Convention-based configuration (no new public types; `IModuleConfiguration<TFluentConfiguration>` and `IConfigurableModule<TApplication, TBuilder, TFluentConfiguration>` come from `Pantheon`):

- Looked up by name `<ModuleClassName>Configuration` in the module's namespace using `configurationAssembly.GetType(...)`. For generic module type names, the `` `N `` arity suffix is stripped before appending `Configuration`.
- `configurationAssembly` defaults to `Assembly.GetCallingAssembly()` of `DiscoverModules`; `AddModulesFromAssemblies` passes its own calling assembly explicitly. Both methods use `[MethodImpl(MethodImplOptions.NoInlining)]` to preserve that caller.
- The configuration class must be concrete, non-generic, and implement `IModuleConfiguration<TFluentConfiguration>` where `TFluentConfiguration` is the third generic argument of the module's single matching `IConfigurableModule<TApplication, TBuilder, TFluentConfiguration>` contract; it must have a public parameterless constructor. Its `Configure(TFluentConfiguration fluentConfiguration)` method is called with the module's `FluentConfiguration` property.
- If no matching configuration type exists, no configuration is applied and the module's defaults are retained.

## Usage

Discover, sort, and register in one call:

```csharp
using System.Reflection;
using Pantheon;
using Pantheon.AspNet;
using Pantheon.Discovery;

var builder = ModularWebApplication.CreateBuilder(args);
var application =
    new ModularApplication<ModularWebApplication, ModularWebApplicationBuilder>(builder);

application.AddModulesFromAssemblies([Assembly.GetExecutingAssembly()]);
await application.RunAsync();
```

Supply a factory when a discovered module needs constructor arguments:

```csharp
application.AddModulesFromAssemblies(
    [Assembly.GetExecutingAssembly()],
    moduleType => moduleType == typeof(ReportingModule)
        ? new ReportingModule(reportingOptions)
        : (IModule<ModularWebApplication, ModularWebApplicationBuilder>)
            Activator.CreateInstance(moduleType)!);
```

The stages can also be called independently, which allows specifying the configuration assembly explicitly:

```csharp
var modules = ModuleDiscovery.DiscoverModules<ModularWebApplication, ModularWebApplicationBuilder>(
    [Assembly.GetExecutingAssembly()],
    configurationAssembly: typeof(MyModuleConfiguration).Assembly);
var ordered = ModuleDependencySorter.SortModules(modules);
foreach (var module in ordered)
{
    application.AddModule(module);
}
```

## Behavior and constraints

- **Type filter:** `IsModuleType` accepts concrete, non-abstract, closed classes assignable to `IModule<TApplication, TBuilder>`; open generic definitions and interfaces are skipped. Each distinct `Type` is created only once, even if listed in multiple assemblies. Results are in assembly and `GetTypes()` enumeration order.
- **Instantiation:** When `moduleFactory` is null, `Activator.CreateInstance(moduleType)` requires a public parameterless constructor. The factory takes the discovered `Type` and must return an `IModule<TApplication, TBuilder>` instance. The factory runs during discovery, before any `ConfigureBuilder` callback; the application's `IServiceProvider` has not been built yet.
- **Dependency ordering:** `IModule.Dependencies` is a `Type[]` of module types that must also be present in the collection. Duplicate dependency entries are deduplicated via `Distinct()`. A topological sort (`PriorityQueue<Type, int>` keyed by original input index) places dependencies before dependents and preserves input order where possible. Dependencies are never auto-added.
- **Configuration timing:** Convention configuration is applied immediately after each module instance is created, before sorting and before `ConfigureBuilder`.
- **No DI lifetimes:** Modules are created by reflection or the supplied factory, not resolved from the DI container.

All package-detected errors are `PantheonPackageException` (from `Pantheon.Common`) with a stable `Code`; `InnerException` carries exceptions from user factories, constructors, dependency getters, or `Configure` calls (reflection `TargetInvocationException` is unwrapped for configuration errors):

| Code | Cause |
|---|---|
| `PANTHEONMOD000101` | `ReflectionTypeLoadException` while reading `Assembly.GetTypes()` |
| `PANTHEONMOD000102` | Module factory or constructor threw (`InnerException` set) |
| `PANTHEONMOD000103` | Factory returned null or an object not implementing `IModule<TApplication, TBuilder>` |
| `PANTHEONMOD000104` | Duplicate module type in `SortModules` |
| `PANTHEONMOD000105` | `Dependencies` getter threw (`InnerException` set) |
| `PANTHEONMOD000106` | `Dependencies` returned null |
| `PANTHEONMOD000107` | Null entry in `Dependencies` |
| `PANTHEONMOD000108` | Declared dependency was not discovered |
| `PANTHEONMOD000109` | Dependency cycle (or self-dependency) |
| `PANTHEONMOD000110` | `assemblies` collection is null |
| `PANTHEONMOD000111` | Null entry in `assemblies` |
| `PANTHEONMOD000112` | `modules` collection is null |
| `PANTHEONMOD000113` | Null entry in `modules` |
| `PANTHEONMOD000114` | `application` is null |
| `PANTHEONMOD000115` | Convention configuration type found for a module that does not implement the matching `IConfigurableModule` |
| `PANTHEONMOD000116` | Module implements more than one `IConfigurableModule<,,>` for the requested application and builder |
| `PANTHEONMOD000117` | Configuration type is abstract/generic or does not implement `IModuleConfiguration<TFluentConfiguration>` |
| `PANTHEONMOD000118` | `FluentConfiguration` getter threw or returned null (`InnerException` set when it threw) |
| `PANTHEONMOD000119` | Configuration type could not be constructed; requires a public parameterless constructor (`InnerException` set) |
| `PANTHEONMOD000120` | Configuration's `Configure` method threw (`InnerException` set) |

Pitfalls: calling `AddModulesFromAssemblies` from a wrapper method makes that wrapper's assembly the configuration lookup assembly, so pass an explicit `configurationAssembly` to `ModuleDiscovery.DiscoverModules` when calling the stages separately.

## Related packages

- `Pantheon` — defines `IModule<,>`, `IConfigurableModule<,,>`, `IModuleConfiguration<>`, and `ModularApplication<,>`.
- `Pantheon.Common` — defines `PantheonPackageException` and its `Code` property.
- `Pantheon.AspNet` — provides `ModularWebApplication` and `ModularWebApplicationBuilder` used in the standard ASP.NET Core hosting setup.
