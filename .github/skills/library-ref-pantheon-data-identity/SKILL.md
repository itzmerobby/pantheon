---
name: library-ref-pantheon-data-identity
description: User's guide on using the Pantheon.Data.Identity NuGet package. Use when working with Pantheon.Data.Identity.
---

# Pantheon.Data.Identity

`Pantheon.Data.Identity` registers Entity Framework Core stores for ASP.NET Core Identity. It connects an Identity user type to an already registered EF Core `DbContext`; it does not configure the database provider or create the context.

```shell
dotnet add package Pantheon.Data.Identity
dotnet add package Pantheon.AspNet.Identity
```

## Public API

Namespace `Pantheon.Data.Identity`. Package dependencies: `Pantheon.AspNet.Identity`, `Microsoft.AspNetCore.Identity.EntityFrameworkCore` 10.0.16.

- `public sealed class IdentityEntityFrameworkModule<TUser, TDbContext> : IModule<ModularWebApplication, ModularWebApplicationBuilder> where TUser : class where TDbContext : DbContext`
  - `public Type[] Dependencies => [typeof(IdentityModule<TUser>)];` — `IdentityModule<TUser>` comes from `Pantheon.AspNet.Identity` and must be registered in the same `ModularApplication`.
  - `public void ConfigureBuilder(ModularWebApplicationBuilder builder)` — throws `ArgumentNullException.ThrowIfNull(builder)`; creates `new IdentityBuilder(typeof(TUser), builder.Services)` and calls `identityBuilder.AddEntityFrameworkStores<TDbContext>()`.
  - `public void ConfigureApplication(ModularWebApplication app)` — throws `ArgumentNullException.ThrowIfNull(app)` (no other actions).

## Usage

Configure the context with your chosen EF Core provider first, then register both Identity modules:

```csharp
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Pantheon;
using Pantheon.AspNet;
using Pantheon.AspNet.Identity;
using Pantheon.Data.Identity;

var builder = ModularWebApplication.CreateBuilder(args);
builder.Services.AddDbContext<AppIdentityDbContext>(
    options => options.UseSqlite("Data Source=identity.db"));

var application =
    new ModularApplication<ModularWebApplication, ModularWebApplicationBuilder>(builder);
application.AddModule(new IdentityModule<AppUser>());
application.AddModule(
    new IdentityEntityFrameworkModule<AppUser, AppIdentityDbContext>());

await application.RunAsync();

sealed class AppUser : IdentityUser;

sealed class AppIdentityDbContext(DbContextOptions<AppIdentityDbContext> options)
    : IdentityDbContext<AppUser>(options);
```

## Behavior and constraints

- `IdentityModule<TUser>` is a declared dependency, not an automatic one. If it is missing, startup fails with `PantheonPackageException` code `PANTHEONMOD000003` from `Pantheon`'s module dependency validation; register it before running the application.
- `TDbContext` must already be registered in DI (for example, with `AddDbContext` and an EF Core provider) and must include the Identity entities and keys compatible with `TUser` (typically deriving from `IdentityDbContext<TUser>`).
- Install and configure the EF Core provider package used by your context (for example, `Microsoft.EntityFrameworkCore.Sqlite`) and configure relationships or migrations in the context yourself.
- The module targets the concrete `ModularWebApplication` / `ModularWebApplicationBuilder` pair rather than `IApplication` / `IApplicationBuilder<IApplication>`.
- `IdentityModule<TUser>` registers Identity Core, the sign-in manager, the application cookie scheme, authorization services, and authentication/authorization middleware. This package adds only the corresponding Entity Framework stores; it does not add database migrations, endpoints, or account UI.

## Related packages

- `Pantheon.AspNet.Identity` — `IdentityModule<TUser>` and Identity Core setup.
- `Pantheon.Data.Sqlite`, `Pantheon.Data.PostgreSQL` — alternative provider modules (this package uses a directly registered `DbContext`).
- `Pantheon.AspNet` — `ModularWebApplication` / `ModularWebApplicationBuilder`.
- `Pantheon` — `ModularApplication<TApplication, TBuilder>` and module dependency validation.
