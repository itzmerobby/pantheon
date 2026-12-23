---
name: library-ref-pantheon-data
description: User's guide on using the Pantheon.Data NuGet package. Use when working with Pantheon.Data.
---

# Pantheon.Data

`Pantheon.Data` provides provider-neutral EF Core configuration shared by Pantheon database provider modules. It does not select a provider, define entities, run migrations, or replace `DbContext`.

```shell
dotnet add package Pantheon.Data
```

## Public API

Namespace `Pantheon.Data` (depends on `Microsoft.EntityFrameworkCore` 10.0.15).

- `public sealed class DatabaseFluentConfiguration`
  - `public string? ConnectionString { get; private set; }` — `null` until configured.
  - `public Action<DbContextOptionsBuilder>? OptionsConfiguration { get; private set; }` — `null` until configured.
  - `public DatabaseFluentConfiguration UseConnectionString(string connectionString)` — throws `ArgumentException.ThrowIfNullOrWhiteSpace(connectionString)`; sets `ConnectionString`; returns `this`.
  - `public DatabaseFluentConfiguration ConfigureOptions(Action<DbContextOptionsBuilder> configureOptions)` — throws `ArgumentNullException.ThrowIfNull(configureOptions)`; appends via `OptionsConfiguration += configureOptions` so multiple callbacks accumulate in call order; returns `this`.

## Usage

Provider modules accept `DatabaseFluentConfiguration`. Supply the provider-specific connection string and, optionally, EF Core options callbacks:

```csharp
var module = new SqliteDatabaseModule<AppDbContext>();
module.FluentConfiguration
    .UseConnectionString("Data Source=app.db")
    .ConfigureOptions(options => options.EnableDetailedErrors());
```

Or configure the module during registration:

```csharp
application.AddModule<SqliteDatabaseModule<AppDbContext>, DatabaseFluentConfiguration>(
    configuration => configuration
        .UseConnectionString("Data Source=app.db")
        .ConfigureOptions(options => options.EnableDetailedErrors()));
```

## Behavior and constraints

- `UseConnectionString` is required by the provider modules; they throw `InvalidOperationException` during `ConfigureBuilder` when `ConnectionString` is `null`.
- `ConfigureOptions` callbacks run *after* the provider's `UseSqlite` or `UseNpgsql` call. Use them for additional EF Core options, not to replace the selected provider.
- Configuration is mutable until the module's builder callback runs; all fluent methods return `this`.
- Provider modules implement `IConfigurableModule<IApplication, IApplicationBuilder<IApplication>, DatabaseFluentConfiguration>` with contravariant type parameters, so they can be registered with concrete host/application types (such as `ModularWebApplication` / `ModularWebApplicationBuilder`) without an adapter.

## Related packages

- `Pantheon.Data.Sqlite` — SQLite-backed contexts.
- `Pantheon.Data.PostgreSQL` — PostgreSQL (Npgsql)-backed contexts.
- `Pantheon.Data.Identity` — EF Core stores for ASP.NET Core Identity.
- `Pantheon.AspNet` — ASP.NET Core application and builder types.
- `Pantheon` — `ModularApplication<TApplication, TBuilder>` and module contracts.
