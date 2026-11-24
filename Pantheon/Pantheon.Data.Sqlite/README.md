# Pantheon.Data.Sqlite

SQLite provider module for EF Core applications using Pantheon.

```shell
dotnet add package Pantheon.Data.Sqlite
```

Register a context with the Generic Host integration:

```csharp
using Pantheon.Data.Sqlite;
using Pantheon.Data;
using Pantheon;
using Pantheon.DependencyInjection;

var builder = DependencyInjectionApplicationBuilder.CreateBuilder(args);
var application =
    new ModularApplication<DependencyInjectionApplication, DependencyInjectionApplicationBuilder>(builder);

application.AddModule<
    SqliteDatabaseModule<AppDbContext>,
    DatabaseFluentConfiguration>(
    configuration => configuration.UseConnectionString("Data Source=app.db"));

await application.RunAsync();
```

The module registers `TDbContext` with `AddDbContext` and `UseSqlite`. Chain
`ConfigureOptions(...)` on the configuration object to apply additional EF
Core options.
