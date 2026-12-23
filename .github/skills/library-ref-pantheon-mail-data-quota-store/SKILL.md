---
name: library-ref-pantheon-mail-data-quota-store
description: User's guide on using the Pantheon.Mail.DataQuotaStore NuGet package. Use when working with EF Core relational email quota storage.
---

# Pantheon.Mail.DataQuotaStore

`Pantheon.Mail.DataQuotaStore` implements `Pantheon.Mail.IEmailQuotaStore`
using EF Core relational APIs and serializable transactions. It targets
`net10.0` and depends on `Pantheon.Mail`, `Pantheon`,
`Microsoft.EntityFrameworkCore.Relational` `10.0.15`, and a relational provider
supplied by the application.

```shell
dotnet add package Pantheon.Mail.DataQuotaStore
```

## Public API

Namespace `Pantheon.Mail.DataQuotaStore`:

```csharp
public sealed class EmailQuotaCounter
{
    public string ProviderName { get; set; }
    public string DayKey { get; set; }
    public int DayCount { get; set; }
    public string MonthKey { get; set; }
    public int MonthCount { get; set; }
}

public sealed class DataQuotaDbContext : DbContext
{
    public DataQuotaDbContext(DbContextOptions<DataQuotaDbContext> options);
    public DbSet<EmailQuotaCounter> EmailQuotaCounters { get; }
}

public sealed class DataQuotaStoreModule :
    IModule<IApplication, IApplicationBuilder<IApplication>>
{
    public Type[] Dependencies { get; }
    public void ConfigureBuilder(IApplicationBuilder<IApplication> builder);
    public void ConfigureApplication(IApplication app);
}

public sealed class DataQuotaStore : IEmailQuotaStore
{
    public DataQuotaStore(DataQuotaDbContext dbContext, TimeProvider? timeProvider = null);
    public Task<bool> TryReserveAsync(
        string providerName,
        int? dailyLimit,
        int? monthlyLimit,
        CancellationToken cancellationToken = default);
}
```

`DataQuotaDbContext` maps the `email_quota_counters` table and owns its model.
`DataQuotaStoreModule` declares `typeof(MailModule)` as its dependency and
registers `IEmailQuotaStore` as scoped.

## Configure a database provider

Choose any SQL provider package that configures EF Core for the application.
For example:

```csharp
using Pantheon.Data;
using Pantheon.Data.PostgreSQL;
using Pantheon.Mail;
using Pantheon.Mail.DataQuotaStore;

application.AddModule<MailModule>();
application.AddModule<
    PostgreSQLDatabaseModule<DataQuotaDbContext>,
    DatabaseFluentConfiguration>(
    configuration => configuration.UseConnectionString(connectionString));
application.AddModule<DataQuotaStoreModule>();
```

Apply an EF Core migration for `DataQuotaDbContext` before sending email. The
selected database provider must support relational transactions with
`IsolationLevel.Serializable`. Replace `PostgreSQLDatabaseModule` with
`SqliteDatabaseModule` or another provider module as needed; the store itself
does not issue database-specific SQL.

## Reservation behavior

- Provider counters are keyed uniquely by provider name.
- Daily/monthly keys use UTC ISO date/month values.
- `null` limits are unlimited; zero denies all reservations; negative values
  throw `ArgumentOutOfRangeException`.
- Reservations update within a serializable transaction. Database write
  conflicts are retried up to five times, then surfaced.
- Reservations are conservative and are not released on send failure.
