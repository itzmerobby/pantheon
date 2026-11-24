# Pantheon.Discovery

Assembly discovery and dependency ordering for Pantheon modules.

```shell
dotnet add package Pantheon.Discovery
```

Discover modules in one or more assemblies, sort them by their declared
dependencies, and register them with a modular application:

```csharp
using System.Reflection;
using Pantheon;
using Pantheon.Discovery;
using Microsoft.Extensions.DependencyInjection;

var application = new ModularApplication<MyApplication, MyApplicationBuilder>(builder);
application.AddModulesFromAssemblies([Assembly.GetExecutingAssembly()]);
```

By default, discovered modules need a public parameterless constructor. Pass a
factory to create modules that require dependencies:

```csharp
application.AddModulesFromAssemblies(
    [Assembly.GetExecutingAssembly()],
    moduleType => (IModule<MyApplication, MyApplicationBuilder>)ActivatorUtilities.CreateInstance(
        services,
        moduleType));
```

Configurable modules can provide a same-namespace
`<ModuleClassName>Configuration` class implementing
`IModuleConfiguration<TFluentConfiguration>`. Discovery creates that
configuration class using its public parameterless constructor and applies it
to the module's `FluentConfiguration` object. The convention class is looked
up in the calling assembly, not the assembly containing the module. If no
convention configuration class exists, the module's defaults are retained.

The stages are also available individually through
`ModuleDiscovery.DiscoverModules`, `ModuleDependencySorter.SortModules`, and
`ModuleRegistration.RegisterModules`. Package-detected discovery and dependency
configuration failures throw `PantheonPackageException` from the
`Pantheon.Common` package; inspect its `Code` property for stable identification.
Exceptions thrown by user-provided module constructors, factories, or dependency
properties are available as `InnerException`.
