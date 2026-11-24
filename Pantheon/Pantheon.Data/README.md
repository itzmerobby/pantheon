# Pantheon.Data

Provider-neutral EF Core configuration for Pantheon database modules.
Pantheon.Data does not replace EF Core DbContext, LINQ, or provider APIs.

```shell
dotnet add package Pantheon.Data
```

Provider modules share `DatabaseFluentConfiguration` for their connection
string and additional EF Core options:

```csharp
application.AddModule<SqliteDatabaseModule<AppDbContext>, DatabaseFluentConfiguration>(
    configuration =>
    {
        configuration
            .UseConnectionString("Data Source=app.db")
            .ConfigureOptions(options => options.EnableSensitiveDataLogging());
    });
```

See the SQLite and PostgreSQL provider package READMEs for provider-specific
registration examples.
