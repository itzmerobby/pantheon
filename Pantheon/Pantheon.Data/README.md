# Pantheon.Data

`Pantheon.Data` provides shared EF Core configuration for Pantheon database
provider modules. It does not select a provider, define entities, run
migrations, or replace `DbContext`.

```shell
dotnet add package Pantheon.Data
```

## Configure a provider module

Provider modules accept `DatabaseFluentConfiguration`. Supply the
provider-specific connection string and, optionally, an EF Core options
callback:

```csharp
var module = new SqliteDatabaseModule<AppDbContext>();
module.FluentConfiguration
    .UseConnectionString("Data Source=app.db")
    .ConfigureOptions(options => options.EnableDetailedErrors());
```

The connection string is required by the provider module. `ConfigureOptions`
callbacks are applied after the provider's `UseSqlite` or `UseNpgsql`
configuration. Use these callbacks for additional EF Core options, not to
replace the selected provider.

## Choose a provider

- [`Pantheon.Data.Sqlite`](../Pantheon.Data.Sqlite/README.md) registers
  SQLite-backed contexts.
- [`Pantheon.Data.PostgreSQL`](../Pantheon.Data.PostgreSQL/README.md)
  registers PostgreSQL-backed contexts.
- [`Pantheon.Data.Identity`](../Pantheon.Data.Identity/README.md) registers
  EF Core stores for ASP.NET Core Identity.

The database modules implement Pantheon's interface-level module contracts.
Your host must invoke their builder callback before building the application,
then invoke their application callback. If you use
`ModularApplication<TApplication, TBuilder>`, provide an adapter that bridges
these module contracts to the concrete application and builder types.
[`Pantheon.AspNet`](../Pantheon.AspNet/README.md) supplies an ASP.NET Core
builder, but does not include that module adapter.
