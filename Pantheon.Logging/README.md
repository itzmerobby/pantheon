# Pantheon.Logging

`Pantheon.Logging` configures `Microsoft.Extensions.Logging` for Pantheon
applications. It sets an optional minimum level and exposes the standard
`ILoggingBuilder` for provider configuration; it does not install a logging
provider by itself.

```shell
dotnet add package Pantheon.Logging
dotnet add package Microsoft.Extensions.Logging.Console
```

## Configure logging

```csharp
using Microsoft.Extensions.Logging;
using Pantheon;
using Pantheon.AspNet;
using Pantheon.Logging;

var builder = ModularWebApplication.CreateBuilder(args);
var application =
    new ModularApplication<ModularWebApplication, ModularWebApplicationBuilder>(builder);

application.AddModule<LoggingModule, LoggingFluentConfiguration>(
    configuration => configuration
        .SetMinimumLevel(LogLevel.Information)
        .Configure(logging => logging.AddConsole()));

await application.RunAsync();
```

The module also supports Pantheon's general
`IApplication`/`IApplicationBuilder<IApplication>` contracts. Add other
providers using their normal `ILoggingBuilder` extensions. Services can
consume `ILogger<T>` through dependency injection.

`Configure` callbacks are applied to the logging builder; `SetMinimumLevel`
sets the global minimum. Configure category-specific filters and provider
options through the standard Microsoft logging APIs.
