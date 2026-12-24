# Pantheon.AspNet.Identity.MailIntegration

`Pantheon.AspNet.Identity.MailIntegration` adapts `Pantheon.Mail.IMailSender`
to ASP.NET Core Identity's generic and non-generic email sender interfaces.

```shell
dotnet add package Pantheon.AspNet.Identity.MailIntegration
```

Register `MailModule`, an email provider module, `CompositeMailModule` from
`Pantheon.Mail.Composite`, `IdentityModule<TUser>`, and then
`IdentityMailIntegrationModule<TUser>`:

```csharp
using Microsoft.AspNetCore.Identity;
using Pantheon;
using Pantheon.AspNet;
using Pantheon.AspNet.Identity;
using Pantheon.AspNet.Identity.MailIntegration;
using Pantheon.Mail;
using Pantheon.Mail.Composite;
using Pantheon.Mail.Resend;

var builder = ModularWebApplication.CreateBuilder(args);
var application =
    new ModularApplication<ModularWebApplication, ModularWebApplicationBuilder>(builder);

application.AddModule<MailModule>();
application.AddModule<ResendMailModule, ResendMailFluentConfiguration>(
    configuration => configuration.AddProvider(apiKey, "noreply@example.com"));
application.AddModule<CompositeMailModule>();
application.AddModule<IdentityModule<AppUser>>();
application.AddModule<IdentityMailIntegrationModule<AppUser>>();

await application.RunAsync();

sealed class AppUser : IdentityUser;
```

The integration module depends on both `MailModule` and
`IdentityModule<TUser>`. It registers one scoped adapter instance for both
Identity sender interfaces. Confirmation and reset links/codes are HTML-encoded
in message markup; the raw values are used only in the plain-text alternative.
Any send result other than `Sent` is logged by status and raises
`InvalidOperationException`.
