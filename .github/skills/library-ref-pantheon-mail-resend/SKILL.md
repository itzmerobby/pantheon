---
name: library-ref-pantheon-mail-resend
description: User's guide on using the Pantheon.Mail.Resend NuGet package. Use when working with Pantheon.Mail.Resend.
---

# Pantheon.Mail.Resend

`Pantheon.Mail.Resend` registers one or more Resend email providers for
`Pantheon.Mail`. It targets `net10.0` and depends on `Pantheon.Mail`, `Pantheon`,
and `Microsoft.Extensions.Http` `10.0.15`.

```shell
dotnet add package Pantheon.Mail.Resend
```

## Public API

Namespace `Pantheon.Mail.Resend`:

```csharp
public sealed class ResendMailFluentConfiguration
{
    public TimeSpan Timeout { get; }
    public Action<HttpClient>? HttpClientConfiguration { get; }
    public ResendMailFluentConfiguration AddProvider(string apiKey, string from, string? name = null);
    public ResendMailFluentConfiguration UseTimeout(TimeSpan timeout);
    public ResendMailFluentConfiguration ConfigureHttpClient(Action<HttpClient> configure);
}

public sealed class ResendMailModule :
    IConfigurableModule<IApplication, IApplicationBuilder<IApplication>, ResendMailFluentConfiguration>
{
    public ResendMailFluentConfiguration FluentConfiguration { get; }
    public Type[] Dependencies { get; }
    public void ConfigureBuilder(IApplicationBuilder<IApplication> builder);
    public void ConfigureApplication(IApplication app);
}

public sealed class ResendEmailProvider : IEmailProvider
{
    public const string ProviderType = "Resend";
    public ResendEmailProvider(
        HttpClient httpClient,
        string apiKey,
        string from,
        ILogger<ResendEmailProvider> logger,
        string? name = null);
    public string Name { get; }
    public Task<SendResult> SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}
```

`AddProvider` validates the API key and sender address; a non-null name must
not be whitespace. Call it multiple times to add providers in priority order.
The default timeout is 10 seconds. `UseTimeout` accepts a positive duration or
`Timeout.InfiniteTimeSpan`. `ConfigureHttpClient` callbacks are appended and
applied to the named client. The module requires at least one configured
provider and declares `typeof(MailModule)` as its dependency.

## Behavior

- Sends `POST https://api.resend.com/emails` with Bearer authentication.
- Sends HTML content and includes plain text only when `EmailMessage.Text` is
  non-null.
- Success maps to `Sent`. Rate limits and a recognized invalid API key map to
  `Unavailable`; other 4xx responses map to `Rejected`; 5xx, network failures,
  and timeouts map to `Unknown`.
- Caller-requested cancellation is rethrown. Provider response messages are
  used only to classify invalid API keys and are never returned verbatim.

Register `MailModule` first, then `ResendMailModule`, and add
`CompositeMailModule` from `Pantheon.Mail.Composite` to expose `IMailSender`.
Keep API keys in a secret store and use a sender address verified with Resend.
