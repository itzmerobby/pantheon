---
name: library-ref-pantheon-mail-composite
description: User's guide on using the Pantheon.Mail.Composite NuGet package. Use when working with Pantheon.Mail.Composite.
---

# Pantheon.Mail.Composite

`Pantheon.Mail.Composite` provides `CompositeEmailProvider` and its dedicated
module registering `IMailSender`. It targets `net10.0` and depends on
`Pantheon.Mail` and `Pantheon`.

```shell
dotnet add package Pantheon.Mail.Composite
```

## Public API

Namespace `Pantheon.Mail.Composite`:

```csharp
public sealed class CompositeEmailProvider : IMailSender
{
    public CompositeEmailProvider(IEnumerable<IEmailProvider> providers);
    public Task<SendResult> SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}

public sealed class CompositeMailModule :
    IModule<IApplication, IApplicationBuilder<IApplication>>
{
    public Type[] Dependencies { get; }
    public void ConfigureBuilder(IApplicationBuilder<IApplication> builder);
    public void ConfigureApplication(IApplication app);
}
```

`CompositeMailModule` declares `typeof(MailModule)` as its dependency. Its
builder registration resolves providers by calling `GetServices<IEmailProvider>()`
and passes the result to `new CompositeEmailProvider(...)`, registering both
`CompositeEmailProvider` and `IMailSender` as scoped services. Call
`ConfigureBuilder` after provider modules have added their `IEmailProvider`
registrations; service resolution happens after all modules have run.

## Failover behavior

- Providers are tried in service registration order with the original message.
- `Sent` and `Rejected` stop processing. `Unavailable` and `Unknown` continue.
- The last non-terminal result is returned. If no providers are registered, the
  result is `Unavailable` with detail `No email providers configured`.

## Composition

```csharp
using Pantheon;
using Pantheon.AspNet;
using Pantheon.Mail;
using Pantheon.Mail.Composite;
using Pantheon.Mail.Resend;

application.AddModule<MailModule>();
application.AddModule<ResendMailModule, ResendMailFluentConfiguration>(
    configuration => configuration.AddProvider(apiKey, "noreply@example.com"));
application.AddModule<CompositeMailModule>();
```
