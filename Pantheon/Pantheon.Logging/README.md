# Pantheon.Logging

`Pantheon.Logging` applies Microsoft.Extensions.Logging configuration to
Generic Host and ASP.NET Core Pantheon applications. It does not add a logging
provider by itself; configure providers through the standard `ILoggingBuilder`
API.

```shell
dotnet add package Pantheon.Logging
dotnet add package Microsoft.Extensions.Logging.Console
```

Register the module and configure the minimum level and providers:

```csharp
using Pantheon;
using Pantheon.DependencyInjection;
using Pantheon.Logging;
using Microsoft.Extensions.Logging;

var builder = DependencyInjectionApplicationBuilder.CreateBuilder(args);
var application =
    new ModularApplication<DependencyInjectionApplication, DependencyInjectionApplicationBuilder>(builder);

application.AddModule<LoggingModule, LoggingFluentConfiguration>(
    configuration => configuration
        .SetMinimumLevel(LogLevel.Information)
        .Configure(logging => logging.AddConsole()));
```

The same module can be registered with a `ModularWebApplicationBuilder`.
Services can then consume `ILogger<T>` through dependency injection as usual.
