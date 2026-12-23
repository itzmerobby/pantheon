# Pantheon.Logging.Sentry

`Pantheon.Logging.Sentry` adds Sentry as a logging provider for Pantheon
applications. When registered with `ModularWebApplicationBuilder`, it also
configures Sentry's ASP.NET Core request integration.

```shell
dotnet add package Pantheon.Logging.Sentry
```

## Configure a web application

Provide the DSN from deployment configuration rather than committing it:

```csharp
using Microsoft.Extensions.Logging;
using Pantheon;
using Pantheon.AspNet;
using Pantheon.Logging.Sentry;

var builder = ModularWebApplication.CreateBuilder(args);
var application =
    new ModularApplication<ModularWebApplication, ModularWebApplicationBuilder>(builder);

application.AddModule<SentryLoggingModule, SentryLoggingFluentConfiguration>(
    configuration => configuration
        .UseDsn(Environment.GetEnvironmentVariable("SENTRY_DSN")
            ?? throw new InvalidOperationException("Set SENTRY_DSN."))
        .ConfigureLogging(options =>
            options.MinimumBreadcrumbLevel = LogLevel.Information)
        .ConfigureAspNetCore(options =>
            options.TracesSampleRate = 0.1));

await application.RunAsync();
```

`ConfigureLogging` receives `SentryLoggingOptions`. `ConfigureAspNetCore`
receives `SentryAspNetCoreOptions`; use it for request integration settings
such as tracing. The module configures Sentry before the wrapped web
application is built.

The module also supports Pantheon's general
`IApplication`/`IApplicationBuilder<IApplication>` logging path. In that
path, `ConfigureLogging` configures the Sentry logging provider; the
ASP.NET-specific DSN and request options are applied only when using
`ModularWebApplicationBuilder`. Configure SDK initialization for a
non-ASP.NET host using the appropriate Sentry host integration.

Review Sentry's official
[ASP.NET Core setup and options](https://docs.sentry.io/platforms/dotnet/guides/aspnetcore/)
for deployment, data handling, and sampling guidance.
