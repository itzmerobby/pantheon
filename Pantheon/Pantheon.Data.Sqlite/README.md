# Pantheon.Data.Sqlite

`Pantheon.Data.Sqlite` registers an EF Core `DbContext` configured with the
SQLite provider. It does not create migrations or define the context's
entities.

```shell
dotnet add package Pantheon.Data.Sqlite
```

## Register a context

The module exposes builder and application callbacks against Pantheon's
interface-level module contract. This example invokes those callbacks directly
with the ASP.NET Core adapter:

```csharp
using Pantheon;
using Pantheon.AspNet;
using Pantheon.Data;
using Pantheon.Data.Sqlite;

var builder = ModularWebApplicationBuilder.Create(args);
var module = new SqliteDatabaseModule<AppDbContext>();
module.FluentConfiguration
    .UseConnectionString("Data Source=app.db")
    .ConfigureOptions(options => options.EnableDetailedErrors());
module.ConfigureBuilder(builder);

var app = builder.Build();
module.ConfigureApplication(app);
await app.RunAsync();
```

`AppDbContext` is your application's `DbContext`. The module registers it with
`AddDbContext` and configures `UseSqlite`. A connection string is required;
additional EF Core configuration is optional. For production deployments,
consider the database file's location, permissions, backup, and persistence
requirements. `ConfigureBuilder` must run before `Build`, and
`ConfigureApplication` after it. A `ModularApplication` with concrete generic
types needs an adapter to register this interface-level module; the package
does not provide that adapter.
