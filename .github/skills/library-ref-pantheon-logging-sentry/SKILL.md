---
name: library-ref-pantheon-logging-sentry
description: User's guide on using the Pantheon.Logging.Sentry NuGet package. Use when working with Pantheon.Logging.Sentry.
---

# Pantheon.Logging.Sentry

`Pantheon.Logging.Sentry` adds Sentry as a logging provider for Pantheon applications. When registered with `ModularWebApplicationBuilder`, it also configures Sentry's ASP.NET Core request integration.

```shell
dotnet add package Pantheon.Logging.Sentry
```

## Public API

Namespace `Pantheon.Logging.Sentry`. Package dependencies: `Pantheon.AspNet`, `Sentry.AspNetCore` 7.0.1, `Sentry.Extensions.Logging` 7.0.1.

- `public sealed class SentryLoggingFluentConfiguration`
  - `public string? Dsn { get; private set; }` — `null` until set.
  - `public Action<SentryLoggingOptions>? LoggingOptionsConfiguration { get; private set; }`
  - `public Action<SentryAspNetCoreOptions>? AspNetCoreOptionsConfiguration { get; private set; }`
  - `public SentryLoggingFluentConfiguration UseDsn(string dsn)` — throws `ArgumentException.ThrowIfNullOrWhiteSpace(dsn)`; sets `Dsn`; returns `this`.
  - `public SentryLoggingFluentConfiguration ConfigureLogging(Action<SentryLoggingOptions> configure)` — throws `ArgumentNullException.ThrowIfNull(configure)`; appends via `LoggingOptionsConfiguration += configure`; returns `this`.
  - `public SentryLoggingFluentConfiguration ConfigureAspNetCore(Action<SentryAspNetCoreOptions> configure)` — throws `ArgumentNullException.ThrowIfNull(configure)`; appends via `AspNetCoreOptionsConfiguration += configure`; returns `this`.

- `public sealed class SentryLoggingModule : IConfigurableModule<IApplication, IApplicationBuilder<IApplication>, SentryLoggingFluentConfiguration>, IConfigurableModule<ModularWebApplication, ModularWebApplicationBuilder, SentryLoggingFluentConfiguration>`
  - `public SentryLoggingFluentConfiguration FluentConfiguration { get; } = new();`
  - `public Type[] Dependencies => [];`
  - `public void ConfigureBuilder(IApplicationBuilder<IApplication> builder)` — throws `ArgumentNullException.ThrowIfNull(builder)`; calls `builder.Services.AddLogging(logging => logging.AddSentry(options => FluentConfiguration.LoggingOptionsConfiguration?.Invoke(options)))`.
  - `public void ConfigureApplication(IApplication app)` — no-op.
  - `public void ConfigureBuilder(ModularWebApplicationBuilder builder)` — throws `ArgumentNullException.ThrowIfNull(builder)`; calls `builder.Logging.AddSentry(options => FluentConfiguration.LoggingOptionsConfiguration?.Invoke(options))` and `builder.Builder.UseSentry(options => { if (FluentConfiguration.Dsn is not null) options.Dsn = FluentConfiguration.Dsn; FluentConfiguration.AspNetCoreOptionsConfiguration?.Invoke(options); })`.
  - `public void ConfigureApplication(ModularWebApplication app)` — no-op.

## Usage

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

`ConfigureLogging` receives `SentryLoggingOptions`; `ConfigureAspNetCore` receives `SentryAspNetCoreOptions` (for request integration settings such as tracing).

## Behavior and constraints

- All configuration is applied in `ConfigureBuilder`, before the wrapped web application is built; `ConfigureApplication` is empty.
- `Dsn` and `ConfigureAspNetCore` are applied only in the `ModularWebApplicationBuilder` path, via `UseSentry` on `builder.Builder` (a `WebApplicationBuilder`), where `Dsn` is assigned before `ConfigureAspNetCore` callbacks run.
- In the general `IApplication` / `IApplicationBuilder<IApplication>` path, only `ConfigureLogging` callbacks are passed to `AddSentry`; `UseDsn` and `ConfigureAspNetCore` have no effect there. Configure SDK initialization for a non-ASP.NET host using the appropriate Sentry host integration.
- The module does not throw when `Dsn` is unset; Sentry can resolve the DSN from its own configuration sources, but `UseDsn` rejects null/empty/whitespace values.
- Multiple `ConfigureLogging` and `ConfigureAspNetCore` callbacks accumulate in call order. Review Sentry's official ASP.NET Core setup and options for deployment, data handling, and sampling guidance.

## Related packages

- `Pantheon.Logging` — general `LoggingModule` / `LoggingFluentConfiguration`.
- `Pantheon.ErrorReporting.Sentry` — Sentry implementation of `IErrorReporter`.
- `Pantheon.AspNet` — `ModularWebApplication` / `ModularWebApplicationBuilder`.
- `Pantheon` — `ModularApplication<TApplication, TBuilder>` and module contracts.
