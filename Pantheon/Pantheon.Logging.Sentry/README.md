# Pantheon.Logging.Sentry

`Pantheon.Logging.Sentry` adds Sentry logging and initializes the Sentry SDK for
Pantheon Generic Host applications. When used with ASP.NET Core, it also enables
Sentry's request integration. The DSN can be supplied from application
configuration or environment rather than committed to source control.

```shell
dotnet add package Pantheon.Logging.Sentry
```

For a Generic Host application, provide the DSN from an environment variable
and configure the logging integration as needed:

```csharp
using Pantheon;
using Pantheon.DependencyInjection;
using Pantheon.Logging.Sentry;
using Microsoft.Extensions.Logging;

var builder = DependencyInjectionApplicationBuilder.CreateBuilder(args);
var application =
    new ModularApplication<DependencyInjectionApplication, DependencyInjectionApplicationBuilder>(builder);

application.AddModule<SentryLoggingModule, SentryLoggingFluentConfiguration>(
    configuration => configuration
        .UseDsn(Environment.GetEnvironmentVariable("SENTRY_DSN")
            ?? throw new InvalidOperationException("Set the SENTRY_DSN environment variable."))
        .ConfigureLogging(options => options.MinimumBreadcrumbLevel = LogLevel.Information));
```

For ASP.NET Core, register the module with `ModularWebApplicationBuilder` in
the same way and use `ConfigureAspNetCore` to set request integration options,
such as tracing sample rates. See the
[Sentry .NET ASP.NET Core documentation](https://docs.sentry.io/platforms/dotnet/guides/aspnetcore/)
for available options and deployment guidance.
