# Pantheon.Mail.DataQuotaStore

`Pantheon.Mail.DataQuotaStore` implements `IEmailQuotaStore` using EF Core
relational APIs and serializable transactions. It targets `net10.0` and depends
on `Pantheon.Mail`, `Pantheon`, and
`Microsoft.EntityFrameworkCore.Relational` `10.0.15`.

```shell
dotnet add package Pantheon.Mail.DataQuotaStore
```

Register `DataQuotaDbContext` with whichever database-provider module the
application uses, then register `MailModule` and `DataQuotaStoreModule`:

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

`DataQuotaDbContext` contains the quota table mapping. Create and apply an EF
Core migration for this context before sending email. Replace
`PostgreSQLDatabaseModule` with `SqliteDatabaseModule` or another relational
provider module as appropriate; each registers the same context type. The store
uses standard EF Core relational operations, not provider-specific SQL. The
selected provider must support serializable transactions. Reservation write
conflicts are retried up to five times and then surfaced.

Daily and monthly boundaries use UTC. `null` limits are unlimited; zero denies
all reservations and negative limits throw. Reservations are conservative and
are not released after send failure.
