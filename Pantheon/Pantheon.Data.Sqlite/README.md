# Pantheon.Data.Sqlite

`Pantheon.Data.Sqlite` registers an EF Core `DbContext` configured with the
SQLite provider. It does not create migrations or define the context's
entities.

```shell
dotnet add package Pantheon.Data.Sqlite
```

## Register a context

Register the module directly with Pantheon's ASP.NET Core
`ModularApplication`:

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

`AppDbContext` is your application's `DbContext`. The module registers it with
`AddDbContext` and configures `UseSqlite`. A connection string is required;
additional EF Core configuration is optional. For production deployments,
consider the database file's location, permissions, backup, and persistence
requirements. `ModularApplication` invokes the module's builder callback
before building the host and its application callback afterward. The module
can be registered with concrete application and builder types without an
adapter.
