---
name: library-ref-pantheon-mail-brevo
description: User's guide on using the Pantheon.Mail.Brevo NuGet package. Use when working with Pantheon.Mail.Brevo.
---

# Pantheon.Mail.Brevo

`Pantheon.Mail.Brevo` registers one or more Brevo transactional email providers
for `Pantheon.Mail`. It targets `net10.0` and depends on `Pantheon.Mail`,
`Pantheon`, and `Microsoft.Extensions.Http` `10.0.15`.

```shell
dotnet add package Pantheon.Mail.Brevo
```

## Public API

Namespace `Pantheon.Mail.Brevo`:

```csharp
public sealed class BrevoMailFluentConfiguration
{
    public TimeSpan Timeout { get; }
    public Action<HttpClient>? HttpClientConfiguration { get; }
    public BrevoMailFluentConfiguration AddProvider(string apiKey, string from, string? name = null);
    public BrevoMailFluentConfiguration UseTimeout(TimeSpan timeout);
    public BrevoMailFluentConfiguration ConfigureHttpClient(Action<HttpClient> configure);
}

public sealed class BrevoMailModule :
    IConfigurableModule<IApplication, IApplicationBuilder<IApplication>, BrevoMailFluentConfiguration>
{
    public BrevoMailFluentConfiguration FluentConfiguration { get; }
    public Type[] Dependencies { get; }
    public void ConfigureBuilder(IApplicationBuilder<IApplication> builder);
    public void ConfigureApplication(IApplication app);
}

public sealed class BrevoEmailProvider : IEmailProvider
{
    public const string ProviderType = "Brevo";
    public BrevoEmailProvider(
        HttpClient httpClient,
        string apiKey,
        string from,
        ILogger<BrevoEmailProvider> logger,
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

- Sends `POST https://api.brevo.com/v3/smtp/email` with `api-key` authentication.
- Sends HTML content and includes plain text only when `EmailMessage.Text` is
  non-null.
- Success maps to `Sent`. Rate limits, insufficient credits, and recognized
  authentication/sender-domain failures map to `Unavailable`; other 4xx
  responses map to `Rejected`; 5xx, network failures, and timeouts map to
  `Unknown`.
- Caller-requested cancellation is rethrown. Response bodies are inspected
  only for a provider error code and are not returned verbatim.

Register `MailModule` first, then `BrevoMailModule`, and add
`CompositeMailModule` from `Pantheon.Mail.Composite` to expose `IMailSender`.
Keep API keys in a secret store and use a sender address verified with Brevo.
