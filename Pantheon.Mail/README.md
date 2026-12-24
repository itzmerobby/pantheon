# Pantheon.Mail

`Pantheon.Mail` defines provider-neutral email contracts, `MailModule`, quota
decoration, and a fake provider. Register `Pantheon.Mail.Composite` to compose
providers into `IMailSender`.

```shell
dotnet add package Pantheon.Mail
```

Register `MailModule` before one or more provider modules, and register
`CompositeMailModule` from `Pantheon.Mail.Composite` to expose `IMailSender`:

```csharp
using Pantheon;
using Pantheon.AspNet;
using Pantheon.Mail;
using Pantheon.Mail.Brevo;
using Pantheon.Mail.Composite;
using Pantheon.Mail.Resend;

var builder = ModularWebApplication.CreateBuilder(args);
var application =
    new ModularApplication<ModularWebApplication, ModularWebApplicationBuilder>(builder);

application.AddModule<MailModule>();
application.AddModule<BrevoMailModule, BrevoMailFluentConfiguration>(
    configuration => configuration.AddProvider(
        Environment.GetEnvironmentVariable("BREVO_API_KEY")
            ?? throw new InvalidOperationException("Set BREVO_API_KEY."),
        "noreply@example.com"));
application.AddModule<ResendMailModule, ResendMailFluentConfiguration>(
    configuration => configuration.AddProvider(
        Environment.GetEnvironmentVariable("RESEND_API_KEY")
            ?? throw new InvalidOperationException("Set RESEND_API_KEY."),
        "noreply@example.com"));
application.AddModule<CompositeMailModule>();

await application.RunAsync();
```

`CompositeMailModule` discovers registered `IEmailProvider` services and exposes
`IMailSender`. Providers run in registration order. Failover continues after
`Unavailable` or `Unknown`, and stops on `Sent` or `Rejected`. `QuotaEmailProvider`
decorates a provider using an `IEmailQuotaStore`. Install
`Pantheon.Mail.DataQuotaStore` for a relational EF Core store, or provide an
application-specific implementation.

`FakeEmailProvider` is available for tests and local development. It records
messages and never contacts an email service.

## Provider packages

- `Pantheon.Mail.Composite` — composite email provider and `IMailSender` module.
- `Pantheon.Mail.Brevo` — Brevo transactional email API module.
- `Pantheon.Mail.Resend` — Resend email API module.
- `Pantheon.Mail.Smtp` — generic SMTP provider module.
- `Pantheon.Mail.DataQuotaStore` — EF Core relational persistent quota store.
- `Pantheon.AspNet.Identity.MailIntegration` — ASP.NET Core Identity email sender adapter.
