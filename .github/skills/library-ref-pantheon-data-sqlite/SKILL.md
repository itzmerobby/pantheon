---
name: library-ref-pantheon-data-sqlite
description: User's guide on using the Pantheon.Data.Sqlite NuGet package. Use when working with Pantheon.Data.Sqlite.
---

# Pantheon.Data.Sqlite

`Pantheon.Data.Sqlite` registers an EF Core `DbContext` configured with the SQLite provider. It does not create migrations or define the context's entities.

```shell
dotnet add package Pantheon.Data.Sqlite
```

## Public API

Namespace `Pantheon.Data.Sqlite`. Package dependencies: `Pantheon.Data`, `Pantheon`, `Microsoft.EntityFrameworkCore.Sqlite` 10.0.15.

- `public sealed class SqliteDatabaseModule<TDbContext> : IConfigurableModule<IApplication, IApplicationBuilder<IApplication>, DatabaseFluentConfiguration> where TDbContext : DbContext`
  - `public DatabaseFluentConfiguration FluentConfiguration { get; } = new();`
  - `public Type[] Dependencies => [];`
  - `public void ConfigureBuilder(IApplicationBuilder<IApplication> builder)` — throws `ArgumentNullException.ThrowIfNull(builder)`; requires `FluentConfiguration.ConnectionString` or throws `InvalidOperationException("A connection string was not configured for SQLite DbContext '<TDbContext.FullName>'.")`; calls `builder.Services.AddDbContext<TDbContext>(options => { options.UseSqlite(connectionString); FluentConfiguration.OptionsConfiguration?.Invoke(options); })`.
  - `public void ConfigureApplication(IApplication app)` — no-op.

`DatabaseFluentConfiguration` comes from `Pantheon.Data` (`UseConnectionString`, `ConfigureOptions`).

## Usage

Register the module directly with Pantheon's ASP.NET Core `ModularApplication`:

```csharp
using Pantheon;
using Pantheon.AspNet;
using Pantheon.Data;
using Pantheon.Data.Sqlite;

var builder = ModularWebApplication.CreateBuilder(args);
var application =
    new ModularApplication<ModularWebApplication, ModularWebApplicationBuilder>(builder);

application.AddModule<SqliteDatabaseModule<AppDbContext>, DatabaseFluentConfiguration>(
    configuration => configuration
        .UseConnectionString("Data Source=app.db")
        .ConfigureOptions(options => options.EnableDetailedErrors()));
await application.RunAsync();
```

`AppDbContext` is your application's `DbContext`. The module registers it via `AddDbContext<TDbContext>` and configures `UseSqlite`.

## Behavior and constraints

- A connection string is required; configure it before the module's `ConfigureBuilder` runs (either through `AddModule`'s configuration callback or `module.FluentConfiguration.UseConnectionString(...)`).
- `ConfigureOptions` callbacks are applied after `UseSqlite`; they can add EF Core options but should not replace the provider.
- The module has no `Dependencies`; `ConfigureApplication` does nothing. `ModularApplication` invokes `ConfigureBuilder` before building the host and `ConfigureApplication` afterward.
- The module's contravariant `IConfigurableModule<IApplication, IApplicationBuilder<IApplication>, DatabaseFluentConfiguration>` contract allows registration with concrete application and builder types without an adapter.
- No migrations, schema creation, or entities are provided. For production deployments, account for the database file's location, permissions, backup, and persistence requirements.

## Related packages

- `Pantheon.Data` — `DatabaseFluentConfiguration`.
- `Pantheon` — `ModularApplication<TApplication, TBuilder>` and module contracts.
- `Pantheon.AspNet` — `ModularWebApplication` / `ModularWebApplicationBuilder`.
- `Pantheon.Data.PostgreSQL`, `Pantheon.Data.Identity`.
