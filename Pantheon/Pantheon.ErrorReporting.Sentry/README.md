# Pantheon.ErrorReporting.Sentry

`Pantheon.ErrorReporting.Sentry` registers Sentry as Pantheon's
`IErrorReporter` for Generic Host and ASP.NET Core applications.

```shell
dotnet add package Pantheon.ErrorReporting.Sentry
```

## Configure Sentry

```csharp
using Pantheon;
using Pantheon.AspNet;
using Pantheon.ErrorReporting;
using Pantheon.ErrorReporting.Sentry;

var builder = ModularWebApplication.CreateBuilder(args);
var application =
    new ModularApplication<ModularWebApplication, ModularWebApplicationBuilder>(builder);

application.AddModule<SentryErrorReportingModule, SentryErrorReportingFluentConfiguration>(
    configuration => configuration
        .UseDsn(Environment.GetEnvironmentVariable("SENTRY_DSN")
            ?? throw new InvalidOperationException("Set SENTRY_DSN."))
        .Configure(options =>
            options.Environment = "production")
        .ConfigureAspNetCore(options =>
            options.TracesSampleRate = 0.1));

await application.RunAsync();
```

Configure the DSN from deployment configuration rather than committing it.
`Configure` applies `SentryOptions`; `ConfigureAspNetCore` applies
`SentryAspNetCoreOptions` to the ASP.NET Core integration.

Application services can depend on `IErrorReporter` without depending on
Sentry. Exception and message context tags, properties, and user details are
applied to the Sentry scope for each report.
