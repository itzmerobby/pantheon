# Pantheon.Data.PostgreSQL

PostgreSQL provider module for EF Core applications using Pantheon.

```shell
dotnet add package Pantheon.Data.PostgreSQL
```

Register a context with the Generic Host integration:

```csharp
using Pantheon.Data.PostgreSQL;
using Pantheon.Data;
using Pantheon;
using Pantheon.DependencyInjection;

var builder = DependencyInjectionApplicationBuilder.CreateBuilder(args);
var application =
    new ModularApplication<DependencyInjectionApplication, DependencyInjectionApplicationBuilder>(builder);
var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__App")
    ?? throw new InvalidOperationException("Connection string 'App' was not configured.");

application.AddModule<
    PostgreSQLDatabaseModule<AppDbContext>,
    DatabaseFluentConfiguration>(
    configuration => configuration.UseConnectionString(connectionString));

await application.RunAsync();
```

The module registers `TDbContext` with `AddDbContext` and `UseNpgsql`. Chain
`ConfigureOptions(...)` on the configuration object to apply additional EF
Core options.
