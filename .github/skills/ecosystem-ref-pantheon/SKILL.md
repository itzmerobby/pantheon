---
name: ecosystem-ref-pantheon
description: Index of the Pantheon .NET modular application ecosystem for consumer coding agents. Use to discover which Pantheon NuGet packages to install, how modules compose together, which host contracts and error codes apply, and which library-ref-pantheon-* skill to load for detailed API usage.
---

# Pantheon Ecosystem Reference

Pantheon is a suite of 24 independently installable .NET 10 (`net10.0`) NuGet packages for composing applications from independent, two-phase modules:

1. `ConfigureBuilder` — register services, options, and host integrations before `Build()`.
2. `ConfigureApplication` — register middleware, routes, and endpoints after `Build()`.

This skill is the ecosystem map for **consumer coding agents**. Load the specific `library-ref-pantheon-*` skill linked below before writing code against a package's detailed API, signatures, or error codes. For contributing to the Pantheon repository itself, use `maintain-pantheon-ecosystem` instead.

## Which package do I need?

| Goal | Install | Skill |
| --- | --- | --- |
| Core module & application abstractions (custom host) | `Pantheon` | `library-ref-pantheon` |
| Shared `PantheonPackageException` error contract | `Pantheon.Common` | `library-ref-pantheon-common` |
| ASP.NET Core `WebApplication` modular host | `Pantheon.AspNet` | `library-ref-pantheon-aspnet` |
| ASP.NET Core Identity + cookie auth/authz | `Pantheon.AspNet.Identity` | `library-ref-pantheon-aspnet-identity` |
| Blazor / Razor Components (Static, Server, Wasm, Auto) | `Pantheon.AspNet.Blazor` | `library-ref-pantheon-aspnet-blazor` |
| Assembly-based module discovery & topological sorting | `Pantheon.Discovery` | `library-ref-pantheon-discovery` |
| Shared EF Core `DatabaseFluentConfiguration` | `Pantheon.Data` | `library-ref-pantheon-data` |
| EF Core SQLite `DbContext` module | `Pantheon.Data.Sqlite` | `library-ref-pantheon-data-sqlite` |
| EF Core PostgreSQL (Npgsql) `DbContext` module | `Pantheon.Data.PostgreSQL` | `library-ref-pantheon-data-postgresql` |
| EF Core stores for ASP.NET Core Identity | `Pantheon.Data.Identity` (+ `Pantheon.AspNet.Identity`) | `library-ref-pantheon-data-identity` |
| Cache provider contracts (`ILocalCache`, `IExternalCache`) | `Pantheon.Caching` | `library-ref-pantheon-caching` |
| Process-local `IDistributedCache` / `ILocalCache` (L1) | `Pantheon.Caching.InMemory` | `library-ref-pantheon-caching-in-memory` |
| Redis `IDistributedCache` / `IExternalCache` (L2 + TTL) | `Pantheon.Caching.Redis` | `library-ref-pantheon-caching-redis` |
| L1 + L2 hybrid `IDistributedCache` with TTL-aware backfill | `Pantheon.Caching.Hybrid` (+ L1 & L2) | `library-ref-pantheon-caching-hybrid` |
| `Microsoft.Extensions.Logging` configuration module | `Pantheon.Logging` | `library-ref-pantheon-logging` |
| Sentry logging & ASP.NET Core request integration | `Pantheon.Logging.Sentry` | `library-ref-pantheon-logging-sentry` |
| Provider-neutral `IErrorReporter` & `NullErrorReporter` | `Pantheon.ErrorReporting` | `library-ref-pantheon-error-reporting` |
| Sentry `IErrorReporter` provider | `Pantheon.ErrorReporting.Sentry` | `library-ref-pantheon-error-reporting-sentry` |
| Provider-neutral mail contracts and ordered sender | `Pantheon.Mail` | `library-ref-pantheon-mail` |
| Brevo transactional email provider module | `Pantheon.Mail.Brevo` (+ `Pantheon.Mail`) | `library-ref-pantheon-mail-brevo` |
| Generic SMTP email provider | `Pantheon.Mail.Smtp` (+ `Pantheon.Mail`) | `library-ref-pantheon-mail-smtp` |
| Resend email provider module | `Pantheon.Mail.Resend` (+ `Pantheon.Mail`) | `library-ref-pantheon-mail-resend` |
| ASP.NET Core Identity email sender adapter | `Pantheon.AspNet.Identity.MailIntegration` (+ `Pantheon.AspNet.Identity`, `Pantheon.Mail`) | `library-ref-pantheon-aspnet-identity-mail-integration` |
| EF Core relational email quota store | `Pantheon.Mail.DataQuotaStore` (+ `Pantheon.Mail`) | `library-ref-pantheon-mail-data-quota-store` |

## Package index

Host column values: **Contracts** (no module class), **Generic** (`IApplication` / `IApplicationBuilder<IApplication>`, usable directly in concrete hosts via contravariance), **Both** (implements both Generic and `ModularWebApplication*` interfaces explicitly), **ASP.NET** (`ModularWebApplication` / `ModularWebApplicationBuilder` only).

### Core & Errors

| Package | Skill | Key types | Host | Purpose |
| --- | --- | --- | --- | --- |
| `Pantheon` | [library-ref-pantheon](../library-ref-pantheon/SKILL.md) | `IApplication`, `IApplicationBuilder<T>`, `IModule<,>`, `IConfigurableModule<,,>`, `IModuleConfiguration<>`, `InlineModule<,>`, `ModularApplication<,>` | Generic | Core abstractions, composition pipeline, and `PANTHEONMOD000001`–`000025` (excluding `15`–`16`). |
| `Pantheon.Common` | [library-ref-pantheon-common](../library-ref-pantheon-common/SKILL.md) | `PantheonPackageException` | Contracts | Shared exception with validated `Code` (`3–12` ASCII letters + `1..999999`). |

### ASP.NET Core Hosting & Web

| Package | Skill | Key types | Host | Purpose |
| --- | --- | --- | --- | --- |
| `Pantheon.AspNet` | [library-ref-pantheon-aspnet](../library-ref-pantheon-aspnet/SKILL.md) | `ModularWebApplication`, `ModularWebApplicationBuilder` | ASP.NET | Forwarding wrappers around `WebApplication` / `WebApplicationBuilder` (`Create`, `CreateSlim`, `CreateEmpty`); owns `PANTHEONMOD000015`–`000016`. |
| `Pantheon.AspNet.Identity` | [library-ref-pantheon-aspnet-identity](../library-ref-pantheon-aspnet-identity/SKILL.md) | `IdentityModule<TUser>`, `IdentityFluentConfiguration` | ASP.NET | Registers Identity Core, `SignInManager`, cookie auth, authz, and auth/authz middleware. Does **not** register a user store. |
| `Pantheon.AspNet.Identity.MailIntegration` | [library-ref-pantheon-aspnet-identity-mail-integration](../library-ref-pantheon-aspnet-identity-mail-integration/SKILL.md) | `IdentityMailIntegrationModule<TUser>`, `IdentityMailSender<TUser>` | ASP.NET | Bridges `IMailSender` to both ASP.NET Core Identity email sender interfaces. |
| `Pantheon.AspNet.Blazor` | [library-ref-pantheon-aspnet-blazor](../library-ref-pantheon-aspnet-blazor/SKILL.md) | `BlazorModule<TApp>`, `BlazorFluentConfiguration` | ASP.NET | Registers Razor Components, antiforgery middleware, and endpoints. Static SSR by default; Server/Wasm/Auto are opt-in. |

### Discovery

| Package | Skill | Key types | Host | Purpose |
| --- | --- | --- | --- | --- |
| `Pantheon.Discovery` | [library-ref-pantheon-discovery](../library-ref-pantheon-discovery/SKILL.md) | `ModuleDiscovery`, `ModuleDependencySorter`, `ModuleRegistration` | Generic | Discovers concrete closed modules from assemblies, topologically sorts by `Dependencies`, applies `<Module>Configuration` convention, registers on `ModularApplication`. Owns `PANTHEONMOD000101`–`000120`. |

### Data & Identity Stores

| Package | Skill | Key types | Host | Purpose |
| --- | --- | --- | --- | --- |
| `Pantheon.Data` | [library-ref-pantheon-data](../library-ref-pantheon-data/SKILL.md) | `DatabaseFluentConfiguration` | Contracts | Shared `UseConnectionString` and `ConfigureOptions` fluent configuration for EF Core provider modules. |
| `Pantheon.Data.Sqlite` | [library-ref-pantheon-data-sqlite](../library-ref-pantheon-data-sqlite/SKILL.md) | `SqliteDatabaseModule<TDbContext>` | Generic | Registers `TDbContext` via `AddDbContext` + `UseSqlite`. |
| `Pantheon.Data.PostgreSQL` | [library-ref-pantheon-data-postgresql](../library-ref-pantheon-data-postgresql/SKILL.md) | `PostgreSQLDatabaseModule<TDbContext>` | Generic | Registers `TDbContext` via `AddDbContext` + `UseNpgsql`. |
| `Pantheon.Data.Identity` | [library-ref-pantheon-data-identity](../library-ref-pantheon-data-identity/SKILL.md) | `IdentityEntityFrameworkModule<TUser, TDbContext>` | ASP.NET | Adds EF Core stores to an existing `IdentityModule<TUser>` for an already-registered `TDbContext`. |

### Caching

| Package | Skill | Key types | Host | Purpose |
| --- | --- | --- | --- | --- |
| `Pantheon.Caching` | [library-ref-pantheon-caching](../library-ref-pantheon-caching/SKILL.md) | `ILocalCache`, `IExternalCache` | Contracts | `IDistributedCache` markers; `IExternalCache` adds `GetTtlAsync`. |
| `Pantheon.Caching.InMemory` | [library-ref-pantheon-caching-in-memory](../library-ref-pantheon-caching-in-memory/SKILL.md) | `InMemoryCachingModule` | Generic | Registers `MemoryDistributedCache` as singleton `ILocalCache` and `IDistributedCache`. |
| `Pantheon.Caching.Redis` | [library-ref-pantheon-caching-redis](../library-ref-pantheon-caching-redis/SKILL.md) | `RedisCachingModule`, `RedisCachingFluentConfiguration` | Generic | Registers `RedisCache` as singleton `IExternalCache` and `IDistributedCache` with `GetTtlAsync` and optional `UseInstanceName`. |
| `Pantheon.Caching.Hybrid` | [library-ref-pantheon-caching-hybrid](../library-ref-pantheon-caching-hybrid/SKILL.md) | `HybridCache`, `HybridCachingModule` | Generic | Composes registered `ILocalCache` (L1) and `IExternalCache` (L2) into singleton `IDistributedCache` with TTL-aware backfill. |

### Logging

| Package | Skill | Key types | Host | Purpose |
| --- | --- | --- | --- | --- |
| `Pantheon.Logging` | [library-ref-pantheon-logging](../library-ref-pantheon-logging/SKILL.md) | `LoggingModule`, `LoggingFluentConfiguration` | Both | Configures optional `SetMinimumLevel` and `ILoggingBuilder` callbacks; installs no provider itself. |
| `Pantheon.Logging.Sentry` | [library-ref-pantheon-logging-sentry](../library-ref-pantheon-logging-sentry/SKILL.md) | `SentryLoggingModule`, `SentryLoggingFluentConfiguration` | Both | Adds Sentry logging provider; also configures ASP.NET Core `UseSentry` + DSN on `ModularWebApplicationBuilder`. |

### Error Reporting

| Package | Skill | Key types | Host | Purpose |
| --- | --- | --- | --- | --- |
| `Pantheon.ErrorReporting` | [library-ref-pantheon-error-reporting](../library-ref-pantheon-error-reporting/SKILL.md) | `IErrorReporter`, `ErrorReportContext`, `ErrorSeverity`, `NullErrorReporter` | Contracts | Provider-neutral async exception/message reporting and flush contracts. |
| `Pantheon.ErrorReporting.Sentry` | [library-ref-pantheon-error-reporting-sentry](../library-ref-pantheon-error-reporting-sentry/SKILL.md) | `SentryErrorReportingModule`, `SentryErrorReportingFluentConfiguration`, `SentryErrorReporter` | Both | Registers singleton `IErrorReporter` backed by Sentry (`SentrySdk.Init` on Generic, `UseSentry` on ASP.NET). |

### Mail

| Package | Skill | Key types | Host | Purpose |
| --- | --- | --- | --- | --- |
| `Pantheon.Mail` | [library-ref-pantheon-mail](../library-ref-pantheon-mail/SKILL.md) | `IEmailProvider`, `IMailSender`, `EmailMessage`, `SendResult`, `MailModule` | Generic | Provider-neutral mail contracts, fake provider, and quota decorator. |
| `Pantheon.Mail.Composite` | [library-ref-pantheon-mail-composite](../library-ref-pantheon-mail-composite/SKILL.md) | `CompositeEmailProvider`, `CompositeMailModule` | Generic | Discovers `IEmailProvider` services via `GetServices` and registers `IMailSender`. |
| `Pantheon.Mail.Brevo` | [library-ref-pantheon-mail-brevo](../library-ref-pantheon-mail-brevo/SKILL.md) | `BrevoMailModule`, `BrevoMailFluentConfiguration`, `BrevoEmailProvider` | Generic | Registers one or more Brevo transactional email providers. |
| `Pantheon.Mail.Smtp` | [library-ref-pantheon-mail-smtp](../library-ref-pantheon-mail-smtp/SKILL.md) | `SmtpMailModule`, `SmtpMailFluentConfiguration`, `SmtpEmailProvider` | Generic | Sends email to a configurable SMTP server; environment checks are left to the application. |
| `Pantheon.Mail.Resend` | [library-ref-pantheon-mail-resend](../library-ref-pantheon-mail-resend/SKILL.md) | `ResendMailModule`, `ResendMailFluentConfiguration`, `ResendEmailProvider` | Generic | Registers one or more Resend email providers. |
| `Pantheon.Mail.DataQuotaStore` | [library-ref-pantheon-mail-data-quota-store](../library-ref-pantheon-mail-data-quota-store/SKILL.md) | `DataQuotaDbContext`, `DataQuotaStoreModule`, `DataQuotaStore` | Generic | Implements persistent quota reservations using EF Core relational transactions. |

## Dependency layers

```text
Pantheon.Common
  └── Pantheon
        ├── Pantheon.Discovery
        ├── Pantheon.AspNet
        │     ├── Pantheon.AspNet.Blazor
        │     ├── Pantheon.AspNet.Identity
        │     │     └── Pantheon.Data.Identity
        │     ├── Pantheon.Logging (+ Pantheon)
        │     ├── Pantheon.Logging.Sentry
        │     └── Pantheon.ErrorReporting.Sentry (+ Pantheon.ErrorReporting)
        ├── Pantheon.Data
        │     ├── Pantheon.Data.Sqlite
        │     └── Pantheon.Data.PostgreSQL
        └── Pantheon.Caching
              ├── Pantheon.Caching.InMemory
              ├── Pantheon.Caching.Redis
              └── Pantheon.Caching.Hybrid
        └── Pantheon.Mail
              ├── Pantheon.Mail.Composite
              ├── Pantheon.Mail.Brevo
              ├── Pantheon.Mail.Smtp
              ├── Pantheon.Mail.Resend
              ├── Pantheon.Mail.DataQuotaStore
              └── Pantheon.AspNet.Identity.MailIntegration (+ Pantheon.AspNet.Identity)
```

`Pantheon.ErrorReporting` has no Pantheon dependencies.

## Minimal ASP.NET Core composition pattern

```csharp
using Pantheon;
using Pantheon.AspNet;

var builder = ModularWebApplication.CreateBuilder(args);
var application =
    new ModularApplication<ModularWebApplication, ModularWebApplicationBuilder>(builder);

// Register modules explicitly in dependency order (or use AddModulesFromAssemblies).
application.AddModule(new InlineModule<ModularWebApplication, ModularWebApplicationBuilder>(
    configureApplication: app => app.Application.MapGet("/", () => "Hello from Pantheon")));

await application.RunAsync();
```

## Cross-package rules & gotchas

- **Single-use application:** `ModularApplication.Run`/`RunAsync` can be called only once per instance (`PANTHEONMOD000001`). Create a new instance to run again.
- **Explicit dependencies, no auto-add:** `ModularApplication` validates `module.Dependencies` against exact concrete `module.GetType()` values at `Run`/`RunAsync` time (`PANTHEONMOD000003`). It never auto-adds or reorders modules. `Pantheon.Discovery` topologically sorts modules but still requires every declared dependency to be present (`PANTHEONMOD000108`, cycles: `PANTHEONMOD000109`).
- **Order-sensitive module pairs:**
  - `InMemoryCachingModule` (`ILocalCache`) and `RedisCachingModule` (`IExternalCache`) **must** be registered before `HybridCachingModule`. This is enforced by a DI registration check (`InvalidOperationException`), not `Dependencies`.
  - `IdentityModule<TUser>` **must** be registered with `IdentityEntityFrameworkModule<TUser, TDbContext>` (declared in `Dependencies`), and `TDbContext` must already be registered in DI. Register auth-dependent middleware and routes **after** `IdentityModule<TUser>`.
  - `MailModule` **must** be registered before `BrevoMailModule`, `SmtpMailModule`, or `ResendMailModule`; provider modules declare this dependency. `MailModule` registers no services; `CompositeMailModule` (from `Pantheon.Mail.Composite`, declaring `typeof(MailModule)`) discovers registered providers via `GetServices<IEmailProvider>()` and registers scoped `IMailSender`. Providers are tried in service registration order; only `Unavailable` and `Unknown` results fail over. `SmtpMailModule` does not guard registration by environment; the application owns that condition.
  - `IdentityMailIntegrationModule<TUser>` requires both `IdentityModule<TUser>` and `MailModule`, and resolves `IMailSender` supplied by `CompositeMailModule` or a custom registration. `DataQuotaStoreModule` requires `MailModule` and a `DataQuotaDbContext` already registered through the application's chosen relational database module.
- **Host path differences in Sentry modules:**
  - `SentryLoggingModule`: `UseDsn` and `ConfigureAspNetCore` apply **only** on the `ModularWebApplicationBuilder` path; the generic `IApplication` path only invokes `ConfigureLogging`.
  - `SentryErrorReportingModule`: `UseDsn` and `Configure` apply on both paths; `ConfigureAspNetCore` applies **only** on the `ModularWebApplicationBuilder` path.
- **Convention configuration in `Pantheon.Discovery`:** Looks for a concrete, non-generic `<ModuleClassName>Configuration` (with generic `` `N `` stripped) in the module's namespace implementing `IModuleConfiguration<TFluentConfiguration>`, inside `Assembly.GetCallingAssembly()`. If wrapping `AddModulesFromAssemblies`, call `ModuleDiscovery.DiscoverModules` directly with an explicit `configurationAssembly`.
- **Error handling contract:** Switch on `PantheonPackageException.Code`, never `Message`.
  - `PANTHEONMOD000001`–`000014`, `000019`–`000025` — `Pantheon` (`library-ref-pantheon`)
  - `PANTHEONMOD000015`–`000016` — `Pantheon.AspNet` (`library-ref-pantheon-aspnet`)
  - `PANTHEONMOD000101`–`000120` — `Pantheon.Discovery` (`library-ref-pantheon-discovery`)
  - User exceptions in callbacks/factories/host are preserved as `InnerException`; `OperationCanceledException` from `RunAsync` is rethrown unwrapped.
- **What Pantheon intentionally leaves to the app:** EF Core entities/migrations, Identity password/sign-in endpoints and account UI, Blazor WebAssembly client project/publish setup, logging providers for `Pantheon.Logging`, secrets/DSN loading, and cross-instance L1 cache invalidation for `Pantheon.Caching.Hybrid`.
