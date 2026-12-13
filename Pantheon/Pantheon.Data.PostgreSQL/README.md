# Pantheon.Data.PostgreSQL

`Pantheon.Data.PostgreSQL` registers an EF Core `DbContext` configured with
the Npgsql provider. It does not create migrations, run them, or define the
context's entities.

```shell
dotnet add package Pantheon.Data.PostgreSQL
```

## Register a context

The module exposes builder and application callbacks against Pantheon's
interface-level module contract. This example invokes those callbacks directly
with the ASP.NET Core adapter:

```csharp
using Pantheon;
using Pantheon.AspNet;
using Pantheon.Data;
using Pantheon.Data.PostgreSQL;

var builder = ModularWebApplicationBuilder.Create(args);
var module = new PostgreSQLDatabaseModule<AppDbContext>();

var connectionString =
    Environment.GetEnvironmentVariable("ConnectionStrings__App")
    ?? throw new InvalidOperationException("Set ConnectionStrings__App.");

module.FluentConfiguration
    .UseConnectionString(connectionString)
    .ConfigureOptions(options => options.EnableDetailedErrors());
module.ConfigureBuilder(builder);

var app = builder.Build();
module.ConfigureApplication(app);
await app.RunAsync();
```

`AppDbContext` is your application's `DbContext`. The module registers it with
`AddDbContext` and configures `UseNpgsql`. A connection string is required;
additional EF Core configuration is optional. Load production credentials
from a secret store or environment rather than source control.

`ConfigureBuilder` must run before `Build`, and `ConfigureApplication` after
it. A `ModularApplication` with concrete generic types needs an adapter to
register this interface-level module; the package does not provide that
adapter.
