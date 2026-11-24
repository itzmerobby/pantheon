# Pantheon

A simple library for creating modular applications in C#.

## Installation

```shell
dotnet add package Pantheon
```

Package-detected application configuration and execution failures throw
`PantheonPackageException` from the `Pantheon.Common` package. Its `Code`
property provides a stable identifier; exceptions thrown by module callbacks,
application builders, or applications are available as `InnerException`.

`IApplication` extends `Microsoft.Extensions.Hosting.IHost`, so application
types composed by `ModularApplication` expose the standard host services and
lifecycle methods. Modules remain explicitly registered; use
`ConfigureBuilder` to add services to the host's dependency-injection
container.

The Generic Host builder adapter is included in this package under the
`Pantheon.DependencyInjection` namespace.

## Configurable modules

Implement `IConfigurableModule<TApplication, TBuilder, TFluentConfiguration>`
to expose a typed configuration object. Configure it while registering the
module:

```csharp
application.AddModule<LoggingModule, LoggingConfiguration>(
    configuration => configuration.SetMinimumLevel(LogLevel.Information));
```

For modules that need constructor dependencies, use the factory overload:

```csharp
application.AddModule<LoggingModule, LoggingConfiguration>(
    () => new LoggingModule(loggerFactory),
    configuration => configuration.SetMinimumLevel(LogLevel.Information));
```

Existing `IModule<TApplication, TBuilder>` implementations and
`AddModule(module)` calls remain unchanged.
