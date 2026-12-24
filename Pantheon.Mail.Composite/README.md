# Pantheon.Mail.Composite

`Pantheon.Mail.Composite` provides `CompositeEmailProvider` and its dedicated
`CompositeMailModule`, which discovers registered `IEmailProvider` services by
calling `GetServices<IEmailProvider>()` and passes them to the composite provider.

```shell
dotnet add package Pantheon.Mail.Composite
```

Register `MailModule`, the desired provider modules, and `CompositeMailModule`:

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

Resolve `IMailSender` (or `CompositeEmailProvider`) and send an `EmailMessage`.
Providers are discovered in service registration order. Failover continues after
`Unavailable` or `Unknown`, and stops on `Sent` or `Rejected`. When no providers
are registered, the result is `Unavailable` with detail
`No email providers configured`.

`CompositeMailModule` declares `typeof(MailModule)` as its dependency.
