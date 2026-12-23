---
name: library-ref-pantheon-logging
description: User's guide on using the Pantheon.Logging NuGet package. Use when working with Pantheon.Logging.
---

# Pantheon.Logging

`Pantheon.Logging` configures `Microsoft.Extensions.Logging` for Pantheon applications. It sets an optional minimum level and exposes the standard `ILoggingBuilder` for provider configuration; it does not install a logging provider by itself.

```shell
dotnet add package Pantheon.Logging
dotnet add package Microsoft.Extensions.Logging.Console
```

## Public API

Namespace `Pantheon.Logging`. Package dependencies: `Pantheon`, `Pantheon.AspNet`, `Microsoft.Extensions.Logging` 10.0.15.

- `public sealed class LoggingFluentConfiguration`
  - `public LogLevel? MinimumLevel { get; private set; }` — `null` until set (no default minimum level is applied by the module).
  - `public Action<ILoggingBuilder>? BuilderConfiguration { get; private set; }` — `null` until configured.
  - `public LoggingFluentConfiguration SetMinimumLevel(LogLevel minimumLevel)` — sets `MinimumLevel`; returns `this`.
  - `public LoggingFluentConfiguration Configure(Action<ILoggingBuilder> configure)` — throws `ArgumentNullException.ThrowIfNull(configure)`; appends via `BuilderConfiguration += configure` so multiple callbacks accumulate in call order; returns `this`.

- `public sealed class LoggingModule : IConfigurableModule<IApplication, IApplicationBuilder<IApplication>, LoggingFluentConfiguration>, IConfigurableModule<ModularWebApplication, ModularWebApplicationBuilder, LoggingFluentConfiguration>`
  - `public LoggingFluentConfiguration FluentConfiguration { get; } = new();`
  - `public Type[] Dependencies => [];`
  - `public void ConfigureBuilder(IApplicationBuilder<IApplication> builder)` — throws `ArgumentNullException.ThrowIfNull(builder)`; calls `builder.Services.AddLogging(logging => ConfigureLogging(logging, FluentConfiguration))`.
  - `public void ConfigureApplication(IApplication app)` — no-op.
  - `public void ConfigureBuilder(ModularWebApplicationBuilder builder)` — throws `ArgumentNullException.ThrowIfNull(builder)`; calls `ConfigureLogging(builder.Logging, FluentConfiguration)`.
  - `public void ConfigureApplication(ModularWebApplication app)` — no-op.

`ConfigureLogging` (private) calls `logging.SetMinimumLevel(minimumLevel)` only when `MinimumLevel` is non-null, then invokes `BuilderConfiguration?.Invoke(logging)`.

## Usage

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

Add other providers using their normal `ILoggingBuilder` extensions. Services can consume `ILogger<T>` through dependency injection.

## Behavior and constraints

- No logging provider is added automatically; install and configure one (e.g. `Microsoft.Extensions.Logging.Console`) via `Configure`.
- Global minimum level is applied before `Configure` callbacks, so provider-specific settings in `Configure` can override it.
- Multiple `Configure` callbacks accumulate in registration order; configure category-specific filters and provider options through the standard Microsoft logging APIs.
- Both the general `IApplication` / `IApplicationBuilder<IApplication>` contracts and the concrete `ModularWebApplication` / `ModularWebApplicationBuilder` pair are supported. All work happens in `ConfigureBuilder` (before the host is built); `ConfigureApplication` is empty.

## Related packages

- `Pantheon.Logging.Sentry` — Sentry logging provider module.
- `Pantheon.AspNet` — `ModularWebApplication` / `ModularWebApplicationBuilder`.
- `Pantheon` — `ModularApplication<TApplication, TBuilder>` and module contracts.
