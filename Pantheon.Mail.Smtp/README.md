# Pantheon.Mail.Smtp

`Pantheon.Mail.Smtp` registers an SMTP `IEmailProvider` for
`Pantheon.Mail.Composite` to compose into `IMailSender`.

```shell
dotnet add package Pantheon.Mail.Smtp
```

Configure an SMTP server and sender, then register `MailModule` before
`SmtpMailModule`. For local Mailpit, the default SMTP endpoint is
`localhost:1025`:

```csharp
application.AddModule<SmtpMailModule, SmtpMailFluentConfiguration>(
    configuration => configuration
        .UseSmtpServer("localhost", 1025)
        .UseSender("noreply@example.test", "Development"));
```

STARTTLS and SMTP credentials can be configured with `UseStartTls` and
`UseCredentials`. The module does not detect or restrict the application
environment; registration conditions remain the application's responsibility:

```csharp
if (isDevelopment)
{
    application.AddModule<SmtpMailModule, SmtpMailFluentConfiguration>(
        configuration => configuration
            .UseSmtpServer("localhost", 1025)
            .UseSender("noreply@example.test"));
}
```

The provider sends HTML and optional plain-text alternatives. SMTP 4xx responses
map to `Unavailable`, 5xx responses and invalid email addresses to `Rejected`,
and transport failures to `Unknown`. Caller-requested cancellation is
re-thrown.
