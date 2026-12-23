# Pantheon.Data.PostgreSQL

`Pantheon.Data.PostgreSQL` registers an EF Core `DbContext` configured with
the Npgsql provider. It does not create migrations, run them, or define the
context's entities.

```shell
dotnet add package Pantheon.Data.PostgreSQL
```

## Register a context

Register the module directly with Pantheon's ASP.NET Core
`ModularApplication`:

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

`AppDbContext` is your application's `DbContext`. The module registers it with
`AddDbContext` and configures `UseNpgsql`. A connection string is required;
additional EF Core configuration is optional. Load production credentials
from a secret store or environment rather than source control.

`ModularApplication` invokes the module's builder callback before building
the host and its application callback afterward. The module can be registered
with concrete application and builder types without an adapter.
