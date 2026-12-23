---
name: library-ref-pantheon-data-postgresql
description: User's guide on using the Pantheon.Data.PostgreSQL NuGet package. Use when working with Pantheon.Data.PostgreSQL.
---

# Pantheon.Data.PostgreSQL

`Pantheon.Data.PostgreSQL` registers an EF Core `DbContext` configured with the Npgsql provider. It does not create migrations, run them, or define the context's entities.

```shell
dotnet add package Pantheon.Data.PostgreSQL
```

## Public API

Namespace `Pantheon.Data.PostgreSQL`. Package dependencies: `Pantheon.Data`, `Pantheon`, `Npgsql.EntityFrameworkCore.PostgreSQL` 10.0.4.

- `public sealed class PostgreSQLDatabaseModule<TDbContext> : IConfigurableModule<IApplication, IApplicationBuilder<IApplication>, DatabaseFluentConfiguration> where TDbContext : DbContext`
  - `public DatabaseFluentConfiguration FluentConfiguration { get; } = new();`
  - `public Type[] Dependencies => [];`
  - `public void ConfigureBuilder(IApplicationBuilder<IApplication> builder)` — throws `ArgumentNullException.ThrowIfNull(builder)`; requires `FluentConfiguration.ConnectionString` or throws `InvalidOperationException("A connection string was not configured for PostgreSQL DbContext '<TDbContext.FullName>'.")`; calls `builder.Services.AddDbContext<TDbContext>(options => { options.UseNpgsql(connectionString); FluentConfiguration.OptionsConfiguration?.Invoke(options); })`.
  - `public void ConfigureApplication(IApplication app)` — no-op.

`DatabaseFluentConfiguration` comes from `Pantheon.Data` (`UseConnectionString`, `ConfigureOptions`).

## Usage

```csharp
using Pantheon;
using Pantheon.AspNet;
using Pantheon.Data;
using Pantheon.Data.PostgreSQL;

var builder = ModularWebApplication.CreateBuilder(args);
var connectionString =
    Environment.GetEnvironmentVariable("ConnectionStrings__App")
    ?? throw new InvalidOperationException("Set ConnectionStrings__App.");

var application =
    new ModularApplication<ModularWebApplication, ModularWebApplicationBuilder>(builder);
application.AddModule<
    PostgreSQLDatabaseModule<AppDbContext>,
    DatabaseFluentConfiguration>(
        configuration => configuration
            .UseConnectionString(connectionString)
            .ConfigureOptions(options => options.EnableDetailedErrors()));
await application.RunAsync();
```

`AppDbContext` is your application's `DbContext`. The module registers it via `AddDbContext<TDbContext>` and configures `UseNpgsql`.

## Behavior and constraints

- A connection string is required; configure it before `ConfigureBuilder` runs (via `AddModule`'s configuration callback or `module.FluentConfiguration.UseConnectionString(...)`). Load production credentials from a secret store or environment rather than source control.
- `ConfigureOptions` callbacks are applied after `UseNpgsql`; use them for additional EF Core options, not to replace the provider.
- The module has no `Dependencies`; `ConfigureApplication` does nothing. `ModularApplication` invokes `ConfigureBuilder` before building the host and `ConfigureApplication` afterward.
- Its contravariant `IConfigurableModule<IApplication, IApplicationBuilder<IApplication>, DatabaseFluentConfiguration>` contract allows registration with concrete application and builder types without an adapter.
- No migrations, migration execution, or entity definitions are provided.

## Related packages

- `Pantheon.Data` — `DatabaseFluentConfiguration`.
- `Pantheon` — `ModularApplication<TApplication, TBuilder>` and module contracts.
- `Pantheon.AspNet` — `ModularWebApplication` / `ModularWebApplicationBuilder`.
- `Pantheon.Data.Sqlite`, `Pantheon.Data.Identity`.
