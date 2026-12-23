---
name: library-ref-pantheon-error-reporting-sentry
description: User's guide on using the Pantheon.ErrorReporting.Sentry NuGet package. Use when working with Pantheon.ErrorReporting.Sentry.
---

# Pantheon.ErrorReporting.Sentry

`Pantheon.ErrorReporting.Sentry` registers Sentry as Pantheon's `IErrorReporter` for Generic Host and ASP.NET Core applications.

```shell
dotnet add package Pantheon.ErrorReporting.Sentry
```

## Public API

Namespace `Pantheon.ErrorReporting.Sentry`. Package dependencies: `Pantheon.AspNet`, `Pantheon.ErrorReporting`, `Sentry.AspNetCore` 7.0.1, `Sentry.Extensions.Logging` 7.0.1.

- `public sealed class SentryErrorReportingFluentConfiguration`
  - `public string? Dsn { get; private set; }` — `null` until set.
  - `public Action<SentryOptions>? SentryOptionsConfiguration { get; private set; }`
  - `public Action<SentryAspNetCoreOptions>? AspNetCoreOptionsConfiguration { get; private set; }`
  - `public SentryErrorReportingFluentConfiguration UseDsn(string dsn)` — throws `ArgumentException.ThrowIfNullOrWhiteSpace(dsn)`; sets `Dsn`; returns `this`.
  - `public SentryErrorReportingFluentConfiguration Configure(Action<SentryOptions> configure)` — throws `ArgumentNullException.ThrowIfNull(configure)`; appends via `SentryOptionsConfiguration += configure`; returns `this`.
  - `public SentryErrorReportingFluentConfiguration ConfigureAspNetCore(Action<SentryAspNetCoreOptions> configure)` — throws `ArgumentNullException.ThrowIfNull(configure)`; appends via `AspNetCoreOptionsConfiguration += configure`; returns `this`.

- `public sealed class SentryErrorReportingModule : IConfigurableModule<IApplication, IApplicationBuilder<IApplication>, SentryErrorReportingFluentConfiguration>, IConfigurableModule<ModularWebApplication, ModularWebApplicationBuilder, SentryErrorReportingFluentConfiguration>`
  - `public SentryErrorReportingFluentConfiguration FluentConfiguration { get; } = new();`
  - `public Type[] Dependencies => [];`
  - `public void ConfigureBuilder(IApplicationBuilder<IApplication> builder)` — throws `ArgumentNullException.ThrowIfNull(builder)`; calls `SentrySdk.Init(options => { if (Dsn is not null) options.Dsn = Dsn; SentryOptionsConfiguration?.Invoke(options); })`; registers `AddSingleton<IHub>(HubAdapter.Instance)` and `AddSingleton<IErrorReporter, SentryErrorReporter>()`.
  - `public void ConfigureApplication(IApplication app)` — no-op.
  - `public void ConfigureBuilder(ModularWebApplicationBuilder builder)` — throws `ArgumentNullException.ThrowIfNull(builder)`; calls `builder.Builder.UseSentry(options => { if (Dsn is not null) options.Dsn = Dsn; SentryOptionsConfiguration?.Invoke(options); AspNetCoreOptionsConfiguration?.Invoke(options); })`; registers `AddSingleton<IErrorReporter, SentryErrorReporter>()`.
  - `public void ConfigureApplication(ModularWebApplication app)` — no-op.

- `public sealed class SentryErrorReporter : IErrorReporter`
  - `public SentryErrorReporter(IHub hub)` — throws `ArgumentNullException(nameof(hub))` if null.
  - `public Task CaptureExceptionAsync(Exception exception, ErrorReportContext? context = null, CancellationToken cancellationToken = default)` — throws `ArgumentNullException.ThrowIfNull(exception)` and `cancellationToken.ThrowIfCancellationRequested()`; calls `hub.CaptureException(exception, scope => ApplyContext(scope, context))`; returns `Task.CompletedTask`.
  - `public Task CaptureMessageAsync(string message, ErrorSeverity severity = ErrorSeverity.Error, ErrorReportContext? context = null, CancellationToken cancellationToken = default)` — throws `ArgumentException.ThrowIfNullOrWhiteSpace(message)` and `cancellationToken.ThrowIfCancellationRequested()`; calls `hub.CaptureMessage(message, scope => ApplyContext(scope, context), MapSeverity(severity))`; returns `Task.CompletedTask`.
  - `public async Task FlushAsync(CancellationToken cancellationToken = default)` — checks cancellation, then `await hub.FlushAsync(TimeSpan.FromSeconds(2)).WaitAsync(cancellationToken).ConfigureAwait(false)`.

Context mapping (`ApplyContext`): `Tags` -> `scope.SetTag(key, value)`; `Properties` -> `scope.SetExtra(key, value)`; if `UserId` or `UserName` is non-null, `scope.User = new SentryUser { Id = context.UserId, Username = context.UserName }`.

Severity mapping (`MapSeverity`): `Debug` -> `SentryLevel.Debug`, `Information` -> `SentryLevel.Info`, `Warning` -> `SentryLevel.Warning`, `Error` -> `SentryLevel.Error`, `Fatal` -> `SentryLevel.Fatal`, any other value -> `SentryLevel.Error`.

## Usage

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

Configure the DSN from deployment configuration rather than committing it. Application services can depend on `IErrorReporter` without depending on Sentry; exception and message context tags, properties, and user details are applied to the Sentry scope for each report.

## Behavior and constraints

- `IErrorReporter` is registered as a singleton. All Sentry setup occurs in `ConfigureBuilder`; `ConfigureApplication` is empty.
- `Configure` applies `SentryOptions`; `ConfigureAspNetCore` applies `SentryAspNetCoreOptions` and is used only in the `ModularWebApplicationBuilder` path (via `UseSentry`). In the general `IApplication` path, `SentrySdk.Init` is called and `ConfigureAspNetCore` has no effect; `IHub` is registered as `HubAdapter.Instance`.
- `Dsn` is optional at the API level (no exception if unset) and is assigned before the options callbacks when non-null; `UseDsn` itself rejects null/empty/whitespace. Multiple `Configure` and `ConfigureAspNetCore` callbacks accumulate in call order.
- `CaptureExceptionAsync` and `CaptureMessageAsync` capture synchronously through `IHub` and return completed tasks; they validate their input and honor cancellation before capture.
- `FlushAsync` waits at most 2 seconds via `hub.FlushAsync(TimeSpan.FromSeconds(2))` and observes `cancellationToken`.
- The module defines no exception codes of its own; validation errors are standard `ArgumentException` / `ArgumentNullException` / `OperationCanceledException`.

## Related packages

- `Pantheon.ErrorReporting` — `IErrorReporter`, `ErrorReportContext`, `ErrorSeverity`, `NullErrorReporter`.
- `Pantheon.Logging.Sentry` — Sentry logging provider module.
- `Pantheon.AspNet` — `ModularWebApplication` / `ModularWebApplicationBuilder`.
- `Pantheon` — `ModularApplication<TApplication, TBuilder>` and module contracts.
