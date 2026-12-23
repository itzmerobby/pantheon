using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Pantheon.Mail;

namespace Pantheon.Mail.Brevo
{
    /// <summary>
    /// Configuration for the Brevo mail provider module.
    /// </summary>
    public sealed class BrevoMailFluentConfiguration
    {
        private readonly List<BrevoProviderConfiguration> providers = [];

        /// <summary>Gets the configured provider instances.</summary>
        internal IReadOnlyList<BrevoProviderConfiguration> Providers => providers;

        /// <summary>Gets the HTTP request timeout.</summary>
        public TimeSpan Timeout { get; private set; } = TimeSpan.FromSeconds(10);

        /// <summary>Gets the optional HTTP client configuration.</summary>
        public Action<HttpClient>? HttpClientConfiguration { get; private set; }

        /// <summary>Adds a Brevo provider in send-priority order.</summary>
        public BrevoMailFluentConfiguration AddProvider(
            string apiKey,
            string from,
            string? name = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);
            ArgumentException.ThrowIfNullOrWhiteSpace(from);
            if (name is not null)
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(name);
            }

            providers.Add(new BrevoProviderConfiguration(apiKey, from, name));
            return this;
        }

        /// <summary>Sets the HTTP request timeout.</summary>
        public BrevoMailFluentConfiguration UseTimeout(TimeSpan timeout)
        {
            if (timeout != System.Threading.Timeout.InfiniteTimeSpan && timeout <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(timeout));
            }

            Timeout = timeout;
            return this;
        }

        /// <summary>Adds HTTP client configuration.</summary>
        public BrevoMailFluentConfiguration ConfigureHttpClient(Action<HttpClient> configure)
        {
            ArgumentNullException.ThrowIfNull(configure);
            HttpClientConfiguration += configure;
            return this;
        }
    }

    internal sealed record BrevoProviderConfiguration(string ApiKey, string From, string? Name);

    /// <summary>
    /// Registers one or more Brevo email providers. Add <see cref="MailModule"/> first.
    /// </summary>
    public sealed class BrevoMailModule :
        IConfigurableModule<IApplication, IApplicationBuilder<IApplication>, BrevoMailFluentConfiguration>
    {
        private readonly string httpClientName = $"Pantheon.Mail.Brevo.{Guid.NewGuid():N}";

        /// <inheritdoc />
        public BrevoMailFluentConfiguration FluentConfiguration { get; } = new();

        /// <inheritdoc />
        public Type[] Dependencies => [typeof(MailModule)];

        /// <inheritdoc />
        public void ConfigureBuilder(IApplicationBuilder<IApplication> builder)
        {
            ArgumentNullException.ThrowIfNull(builder);
            if (FluentConfiguration.Providers.Count == 0)
            {
                throw new InvalidOperationException("At least one Brevo provider must be configured.");
            }

            builder.Services.AddHttpClient(httpClientName, client =>
            {
                client.Timeout = FluentConfiguration.Timeout;
                FluentConfiguration.HttpClientConfiguration?.Invoke(client);
            });

            foreach (var providerConfiguration in FluentConfiguration.Providers)
            {
                builder.Services.AddTransient<IEmailProvider>(services =>
                    new BrevoEmailProvider(
                        services.GetRequiredService<IHttpClientFactory>().CreateClient(httpClientName),
                        providerConfiguration,
                        services.GetRequiredService<ILogger<BrevoEmailProvider>>()));
            }
        }

        /// <inheritdoc />
        public void ConfigureApplication(IApplication app)
        {
        }
    }

    /// <summary>
    /// Sends messages using the Brevo transactional email API.
    /// </summary>
    public sealed class BrevoEmailProvider : IEmailProvider
    {
        /// <summary>The provider type name.</summary>
        public const string ProviderType = "Brevo";

        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

        private readonly HttpClient httpClient;
        private readonly BrevoProviderConfiguration configuration;
        private readonly ILogger<BrevoEmailProvider> logger;

        /// <inheritdoc />
        public string Name => configuration.Name ?? ProviderType;

        /// <summary>Creates a Brevo provider instance.</summary>
        public BrevoEmailProvider(
            HttpClient httpClient,
            string apiKey,
            string from,
            ILogger<BrevoEmailProvider> logger,
            string? name = null)
            : this(
                httpClient,
                new BrevoProviderConfiguration(
                    string.IsNullOrWhiteSpace(apiKey)
                        ? throw new ArgumentException("An API key is required.", nameof(apiKey))
                        : apiKey,
                    string.IsNullOrWhiteSpace(from)
                        ? throw new ArgumentException("A sender address is required.", nameof(from))
                        : from,
                    name),
                logger)
        {
        }

        internal BrevoEmailProvider(
            HttpClient httpClient,
            BrevoProviderConfiguration configuration,
            ILogger<BrevoEmailProvider> logger)
        {
            this.httpClient = httpClient;
            this.configuration = configuration;
            this.logger = logger;
        }

        /// <inheritdoc />
        public async Task<SendResult> SendAsync(
            EmailMessage message,
            CancellationToken cancellationToken = default)
        {
            var payload = new Dictionary<string, object?>
            {
                ["sender"] = new { email = configuration.From },
                ["to"] = new[] { new { email = message.To } },
                ["subject"] = message.Subject,
                ["htmlContent"] = message.Html
            };
            if (message.Text is not null)
            {
                payload["textContent"] = message.Text;
            }

            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                "https://api.brevo.com/v3/smtp/email");
            request.Headers.Add("api-key", configuration.ApiKey);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            request.Content = JsonContent.Create(payload, options: JsonOptions);

            try
            {
                using var response = await httpClient.SendAsync(request, cancellationToken);
                if (response.IsSuccessStatusCode)
                {
                    return new SendResult(SendStatus.Sent);
                }

                var errorCode = await MailHttpHelpers.TryReadErrorCodeAsync(response, cancellationToken);
                return MapError(response.StatusCode, errorCode, Name, logger);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (OperationCanceledException)
            {
                return new SendResult(SendStatus.Unknown, "timeout");
            }
            catch (HttpRequestException)
            {
                return new SendResult(SendStatus.Unknown, "network error");
            }
        }

        internal static SendResult MapError(
            HttpStatusCode status,
            string? errorCode,
            string providerName,
            ILogger logger)
        {
            if (status == HttpStatusCode.BadRequest && errorCode is not null)
            {
                if (errorCode.Equals("not_enough_credits", StringComparison.OrdinalIgnoreCase)
                    || errorCode.Equals("Insufficient credits", StringComparison.OrdinalIgnoreCase))
                {
                    return new SendResult(SendStatus.Unavailable, "HTTP 400 (not_enough_credits)");
                }

                if (IsAuthenticationOrDomainError(errorCode))
                {
                    logger.LogError(
                        "Email provider {Provider} rejected authentication or sender domain (HTTP 400, error {ErrorCode}). Check the API key and verified sending domain.",
                        providerName,
                        errorCode);
                    return new SendResult(SendStatus.Unavailable, $"HTTP 400 ({errorCode})");
                }
            }

            return MailHttpHelpers.MapHttpStatus(status, errorCode, providerName, logger);
        }

        private static bool IsAuthenticationOrDomainError(string errorCode) =>
            errorCode is "unauthorized"
                or "api-key not found"
                or "Authentication failed"
                or "permission_denied"
                or "account_under_validation"
                or "Domain does not exist"
                or "DMARC policy requires domain authentication"
                or "DNS records not properly configured";
    }
}
