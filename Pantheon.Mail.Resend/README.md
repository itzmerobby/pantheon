# Pantheon.Mail.Resend

`Pantheon.Mail.Resend` registers one or more Resend email providers as
`IEmailProvider` services for `Pantheon.Mail.Composite` to compose into
`IMailSender`.

```shell
dotnet add package Pantheon.Mail.Resend
```

Register `MailModule` before `ResendMailModule`. `AddProvider` accepts an API key
and verified sender address; call it multiple times to add Resend instances in
priority order. Load credentials from environment variables, user secrets, or
another secret store.

```csharp
application.AddModule<ResendMailModule, ResendMailFluentConfiguration>(
    configuration => configuration
        .AddProvider(apiKey, "noreply@example.com")
        .UseTimeout(TimeSpan.FromSeconds(10)));
```

The provider maps HTTP failures to `SendStatus`, preserves caller cancellation,
and does not include raw provider response bodies in result details.
