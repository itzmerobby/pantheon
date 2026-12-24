---
name: library-ref-pantheon-mail-smtp
description: User's guide on using the Pantheon.Mail.Smtp NuGet package. Use when working with Pantheon.Mail.Smtp.
---

# Pantheon.Mail.Smtp

`Pantheon.Mail.Smtp` registers a configurable SMTP provider. It targets
`net10.0` and depends on `Pantheon.Mail` and
`Pantheon`.

```shell
dotnet add package Pantheon.Mail.Smtp
```

## Public API

Namespace `Pantheon.Mail.Smtp`:

```csharp
public sealed class SmtpMailFluentConfiguration
{
    public string? Host { get; }
    public int Port { get; }
    public bool EnableSsl { get; }
    public string? SenderAddress { get; }
    public string? SenderName { get; }
    public SmtpMailFluentConfiguration UseSmtpServer(string host, int port = 25);
    public SmtpMailFluentConfiguration UseStartTls(bool enabled = true);
    public SmtpMailFluentConfiguration UseCredentials(string username, string password);
    public SmtpMailFluentConfiguration UseSender(string address, string? name = null);
}

public sealed class SmtpMailModule :
    IConfigurableModule<IApplication, IApplicationBuilder<IApplication>, SmtpMailFluentConfiguration>
{
    public SmtpMailFluentConfiguration FluentConfiguration { get; }
    public Type[] Dependencies { get; }
    public void ConfigureBuilder(IApplicationBuilder<IApplication> builder);
    public void ConfigureApplication(IApplication app);
}

public sealed class SmtpEmailProvider : IEmailProvider
{
    public const string ProviderType = "SMTP";
    public SmtpEmailProvider(
        string host,
        int port,
        string senderAddress,
        string? senderName = null,
        bool useStartTls = false,
        NetworkCredential? credentials = null);
    public string Name { get; }
    public Task<SendResult> SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}
```

The host and sender address must be configured before configuring the module.
`UseSmtpServer` validates the host and port; `UseSender` validates the sender
STARTTLS and username/password credentials are optional. The module
declares `typeof(MailModule)` as a dependency, so add `MailModule` first. Add
`CompositeMailModule` from `Pantheon.Mail.Composite` to expose `IMailSender`.

## Behavior

- Sends to the configured SMTP server using a fresh `SmtpClient` per message.
- Includes HTML content and, when provided, a plain-text alternative.
- SMTP 4xx responses and authentication failures (530/535) map to
  `Unavailable`; other SMTP 5xx responses map to `Rejected`; transport failures
  map to `Unknown`. Invalid recipient addresses map to `Rejected`.
- Caller-requested cancellation is rethrown. SMTP response details are limited
  to the status code.
- The module does not inspect the hosting environment or automatically guard
  registration. The application controls whether and when it registers the
  module; Mailpit's usual local endpoint is `localhost:1025`.
