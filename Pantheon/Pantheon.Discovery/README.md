# Pantheon.Discovery

`Pantheon.Discovery` finds Pantheon modules in assemblies, orders them by
their declared module dependencies, and registers them with a
`ModularApplication`.

```shell
dotnet add package Pantheon.Discovery
```

## Discover and register modules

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

Discovery scans for concrete, closed types implementing the matching
`IModule<TApplication, TBuilder>` contract. By default, each discovered module
must have a public parameterless constructor. Supply a factory when a module
needs constructor arguments:

```csharp
application.AddModulesFromAssemblies(
    [Assembly.GetExecutingAssembly()],
    moduleType => moduleType == typeof(ReportingModule)
        ? new ReportingModule(reportingOptions)
        : (IModule<ModularWebApplication, ModularWebApplicationBuilder>)
            Activator.CreateInstance(moduleType)!);
```

The factory runs during discovery, before module builder callbacks. Capture
dependencies that are available at that point; the application's service
provider has not yet been built.

## Dependency ordering and configuration conventions

The `Dependencies` property declares module types that must also be present.
The sorter places dependencies before dependents and preserves input order
where possible. Duplicate module types, missing dependencies, and dependency
cycles fail with `PantheonPackageException`.

For configurable modules, discovery looks in the calling assembly for a
concrete, public-parameterless configuration class named
`<ModuleClassName>Configuration`, in the same namespace as the module. The
class must implement `IModuleConfiguration<TFluentConfiguration>`. If no
matching class exists, the module's defaults are retained. Pass an explicit
configuration assembly to `ModuleDiscovery.DiscoverModules` when using the
discovery stages separately.

The stages can be called independently:

- `ModuleDiscovery.DiscoverModules` finds and creates module instances.
- `ModuleDependencySorter.SortModules` orders instances.
- `ModuleRegistration.RegisterModules` registers a prepared module list.

`AddModulesFromAssemblies` performs all three steps. Package-detected
discovery errors are `PantheonPackageException`; inspect `Code` for stable
identification and `InnerException` for failures from user-provided factories
or constructors.
