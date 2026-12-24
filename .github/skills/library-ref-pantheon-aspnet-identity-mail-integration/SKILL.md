---
name: library-ref-pantheon-aspnet-identity-mail-integration
description: User's guide on using the Pantheon.AspNet.Identity.MailIntegration NuGet package. Use when working with ASP.NET Core Identity and Pantheon.Mail.
---

# Pantheon.AspNet.Identity.MailIntegration

`Pantheon.AspNet.Identity.MailIntegration` adapts `Pantheon.Mail.IMailSender`
to ASP.NET Core Identity's generic and non-generic email sender interfaces. It
targets `net10.0` and depends on `Pantheon.AspNet.Identity`, `Pantheon.Mail`,
and `Microsoft.AspNetCore.App`.

```shell
dotnet add package Pantheon.AspNet.Identity.MailIntegration
```

## Public API

Namespace `Pantheon.AspNet.Identity.MailIntegration`:

```csharp
public sealed class IdentityMailIntegrationModule<TUser> :
    IModule<ModularWebApplication, ModularWebApplicationBuilder>
    where TUser : class
{
    public Type[] Dependencies { get; }
    public void ConfigureBuilder(ModularWebApplicationBuilder builder);
    public void ConfigureApplication(ModularWebApplication app);
}

public sealed class IdentityMailSender<TUser> :
    Microsoft.AspNetCore.Identity.UI.Services.IEmailSender,
    Microsoft.AspNetCore.Identity.IEmailSender<TUser>
    where TUser : class
{
    public IdentityMailSender(
        IMailSender mailSender,
        ILogger<IdentityMailSender<TUser>> logger);
    public Task SendEmailAsync(string email, string subject, string htmlMessage);
    public Task SendConfirmationLinkAsync(TUser user, string email, string confirmationLink);
    public Task SendPasswordResetLinkAsync(TUser user, string email, string resetLink);
    public Task SendPasswordResetCodeAsync(TUser user, string email, string resetCode);
}
```

The integration module depends on the exact `IdentityModule<TUser>` and
`MailModule` types. Register both modules before
`IdentityMailIntegrationModule<TUser>`, along with an `IMailSender` registration
such as `CompositeMailModule` from `Pantheon.Mail.Composite`. It registers one
scoped adapter instance for both Identity sender interfaces.

## Behavior

- Confirmation and reset link HTML is encoded before interpolation; reset codes
  are encoded in HTML. Raw values are included in plain-text alternatives.
- The legacy `SendEmailAsync` sends the supplied HTML without a generated
  plain-text alternative.
- Any result other than `SendStatus.Sent` logs the status and throws
  `InvalidOperationException`. Provider detail and message content are not
  logged or included in the exception.
- Exceptions thrown by `IMailSender` are not swallowed.
