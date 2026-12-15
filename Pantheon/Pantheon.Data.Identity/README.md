# Pantheon.Data.Identity

`Pantheon.Data.Identity` registers Entity Framework Core stores for
ASP.NET Core Identity. It connects an Identity user type to an already
registered EF Core `DbContext`; it does not configure the database provider
or create the context.

```shell
dotnet add package Pantheon.Data.Identity
dotnet add package Pantheon.AspNet.Identity
```

## Register the Identity context and stores

Configure the context with your chosen EF Core provider, then register both
Identity modules. `IdentityEntityFrameworkModule<TUser, TDbContext>` declares
a dependency on `IdentityModule<TUser>`, so add the Identity module as well.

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

Install the EF Core provider package used by your context (for example,
`Microsoft.EntityFrameworkCore.Sqlite`) and configure any required entity
relationships or migrations in the context. The context type must include the
Identity entities and keys compatible with `TUser`.

`IdentityModule<TUser>` registers Identity Core, the sign-in manager, the
application cookie scheme, authorization services, and authentication and
authorization middleware. This package's EF module adds the corresponding
Entity Framework stores. The EF module does not add database migrations,
endpoints, or account UI.
