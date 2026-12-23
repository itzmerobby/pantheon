---
name: library-ref-pantheon-mail
description: User's guide on using the Pantheon.Mail NuGet package. Use when working with Pantheon.Mail.
---

# Pantheon.Mail

`Pantheon.Mail` defines provider-neutral email contracts, ordered failover,
quota decoration, a fake provider, and `MailModule`. It targets `net10.0` and
depends on `Pantheon` and `Microsoft.Extensions.Logging.Abstractions` `10.0.15`.

```shell
dotnet add package Pantheon.Mail
```

## Public API

Namespace `Pantheon.Mail`:

```csharp
public sealed record EmailMessage(string To, string Subject, string Html, string? Text = null);

public enum SendStatus { Sent, Rejected, Unavailable, Unknown }
public sealed record SendResult(SendStatus Status, string? Detail = null);

public interface IEmailProvider
{
    string Name { get; }
    Task<SendResult> SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}

public interface IMailSender
{
    Task<SendResult> SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}

public sealed class MailModule :
    IModule<IApplication, IApplicationBuilder<IApplication>>
{
    public Type[] Dependencies { get; }
    public void ConfigureBuilder(IApplicationBuilder<IApplication> builder);
    public void ConfigureApplication(IApplication app);
}

public sealed class CompositeEmailProvider : IMailSender
{
    public CompositeEmailProvider(IEnumerable<IEmailProvider> providers);
    public Task<SendResult> SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}

public interface IEmailQuotaStore
{
    Task<bool> TryReserveAsync(
        string providerName,
        int? dailyLimit,
        int? monthlyLimit,
        CancellationToken cancellationToken = default);
}

public sealed class QuotaEmailProvider : IEmailProvider
{
    public QuotaEmailProvider(
        IEmailProvider innerProvider,
        IEmailQuotaStore quotaStore,
        int? dailyLimit,
        int? monthlyLimit,
        ILogger<QuotaEmailProvider> logger);
    public string Name { get; }
    public Task<SendResult> SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}

public sealed class FakeEmailProvider : IEmailProvider
{
    public string Name { get; init; }
    public List<EmailMessage> Messages { get; }
    public Func<EmailMessage, SendResult>? ResultFactory { get; set; }
    public SendResult DefaultResult { get; set; }
    public void EnqueueResult(SendResult result);
    public Task<SendResult> SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}
```

`MailModule` registers a scoped `IMailSender` backed by `CompositeEmailProvider`.
Its dependencies are empty. Provider modules register individual
`IEmailProvider` services and must follow `MailModule`.

## Failover and quota behavior

- Providers are tried in their registration order with the original message.
- `Sent` and `Rejected` stop processing. `Unavailable` and `Unknown` continue.
- If no providers are registered, the result is `Unavailable` with detail
  `No email providers configured`.
- `QuotaEmailProvider` asks the application-supplied store to reserve before
  forwarding. A denied reservation returns `Unavailable` with detail
  `Quota exhausted`; reservations are not released on send failure.
- `FakeEmailProvider` records messages in memory and checks cancellation before
  recording; it never sends real email.

## Composition

Register `MailModule` before provider modules. See
`library-ref-pantheon-mail-brevo` and `library-ref-pantheon-mail-resend` for
provider configuration, `library-ref-pantheon-mail-data-quota-store` for the
relational EF Core quota store, and
`library-ref-pantheon-aspnet-identity-mail-integration` for the Identity sender
adapter.
