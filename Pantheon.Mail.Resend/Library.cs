using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Pantheon.Mail;

namespace Pantheon.Mail.Resend
{
    /// <summary>
    /// Configuration for the Resend mail provider module.
    /// </summary>
    public sealed class ResendMailFluentConfiguration
    {
        private readonly List<ResendProviderConfiguration> providers = [];

        /// <summary>Gets the configured provider instances.</summary>
        internal IReadOnlyList<ResendProviderConfiguration> Providers => providers;

        /// <summary>Gets the HTTP request timeout.</summary>
        public TimeSpan Timeout { get; private set; } = TimeSpan.FromSeconds(10);

        /// <summary>Gets the optional HTTP client configuration.</summary>
        public Action<HttpClient>? HttpClientConfiguration { get; private set; }

        /// <summary>Adds a Resend provider in send-priority order.</summary>
        public ResendMailFluentConfiguration AddProvider(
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

            providers.Add(new ResendProviderConfiguration(apiKey, from, name));
            return this;
        }

        /// <summary>Sets the HTTP request timeout.</summary>
        public ResendMailFluentConfiguration UseTimeout(TimeSpan timeout)
        {
            if (timeout != System.Threading.Timeout.InfiniteTimeSpan && timeout <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(timeout));
            }

            Timeout = timeout;
            return this;
        }

        /// <summary>Adds HTTP client configuration.</summary>
        public ResendMailFluentConfiguration ConfigureHttpClient(Action<HttpClient> configure)
        {
            ArgumentNullException.ThrowIfNull(configure);
            HttpClientConfiguration += configure;
            return this;
        }
    }

    internal sealed record ResendProviderConfiguration(string ApiKey, string From, string? Name);

    /// <summary>
    /// Registers one or more Resend email providers. Add <see cref="MailModule"/> first.
    /// </summary>
    public sealed class ResendMailModule :
        IConfigurableModule<IApplication, IApplicationBuilder<IApplication>, ResendMailFluentConfiguration>
    {
        private readonly string httpClientName = $"Pantheon.Mail.Resend.{Guid.NewGuid():N}";

        /// <inheritdoc />
        public ResendMailFluentConfiguration FluentConfiguration { get; } = new();

        /// <inheritdoc />
        public Type[] Dependencies => [typeof(MailModule)];

        /// <inheritdoc />
        public void ConfigureBuilder(IApplicationBuilder<IApplication> builder)
        {
            ArgumentNullException.ThrowIfNull(builder);
            if (FluentConfiguration.Providers.Count == 0)
            {
                throw new InvalidOperationException("At least one Resend provider must be configured.");
            }

            builder.Services.AddHttpClient(httpClientName, client =>
            {
                client.Timeout = FluentConfiguration.Timeout;
                FluentConfiguration.HttpClientConfiguration?.Invoke(client);
            });

            foreach (var providerConfiguration in FluentConfiguration.Providers)
            {
                builder.Services.AddTransient<IEmailProvider>(services =>
                    new ResendEmailProvider(
                        services.GetRequiredService<IHttpClientFactory>().CreateClient(httpClientName),
                        providerConfiguration,
                        services.GetRequiredService<ILogger<ResendEmailProvider>>()));
            }
        }

        /// <inheritdoc />
        public void ConfigureApplication(IApplication app)
        {
        }
    }

    /// <summary>
    /// Sends messages using the Resend email API.
    /// </summary>
    public sealed class ResendEmailProvider : IEmailProvider
    {
        /// <summary>The provider type name.</summary>
        public const string ProviderType = "Resend";

        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

        private readonly HttpClient httpClient;
        private readonly ResendProviderConfiguration configuration;
        private readonly ILogger<ResendEmailProvider> logger;

        /// <inheritdoc />
        public string Name => configuration.Name ?? ProviderType;

        /// <summary>Creates a Resend provider instance.</summary>
        public ResendEmailProvider(
            HttpClient httpClient,
            string apiKey,
            string from,
            ILogger<ResendEmailProvider> logger,
            string? name = null)
            : this(
                httpClient,
                new ResendProviderConfiguration(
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

        internal ResendEmailProvider(
            HttpClient httpClient,
            ResendProviderConfiguration configuration,
            ILogger<ResendEmailProvider> logger)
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
                ["from"] = configuration.From,
                ["to"] = new[] { message.To },
                ["subject"] = message.Subject,
                ["html"] = message.Html
            };
            if (message.Text is not null)
            {
                payload["text"] = message.Text;
            }

            using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.resend.com/emails");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", configuration.ApiKey);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            request.Content = JsonContent.Create(payload, options: JsonOptions);

            try
            {
                using var response = await httpClient.SendAsync(request, cancellationToken);
                if (response.IsSuccessStatusCode)
                {
                    return new SendResult(SendStatus.Sent);
                }

                var (errorCode, errorMessage) = await TryReadErrorAsync(response, cancellationToken);
                return MapError(response.StatusCode, errorCode, errorMessage, Name, logger);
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

        private static async Task<(string? Code, string? Message)> TryReadErrorAsync(
            HttpResponseMessage response,
            CancellationToken cancellationToken)
        {
            try
            {
                await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
                using var document = await JsonDocument.ParseAsync(
                    stream,
                    cancellationToken: cancellationToken);
                if (document.RootElement.ValueKind != JsonValueKind.Object)
                {
                    return (null, null);
                }

                string? code = null;
                foreach (var propertyName in new[] { "name", "code" })
                {
                    if (document.RootElement.TryGetProperty(propertyName, out var codeElement)
                        && codeElement.ValueKind == JsonValueKind.String)
                    {
                        code = codeElement.GetString();
                        break;
                    }
                }

                var errorMessage = document.RootElement.TryGetProperty("message", out var messageElement)
                    && messageElement.ValueKind == JsonValueKind.String
                        ? messageElement.GetString()
                        : null;
                return (code, errorMessage);
            }
            catch (JsonException)
            {
                return (null, null);
            }
            catch (IOException)
            {
                return (null, null);
            }
        }

        internal static SendResult MapError(
            HttpStatusCode status,
            string? errorCode,
            string? errorMessage,
            string providerName,
            ILogger logger)
        {
            if (status == HttpStatusCode.BadRequest && IsBadApiKeyError(errorCode, errorMessage))
            {
                logger.LogError(
                    "Email provider {Provider} rejected authentication or sender domain (HTTP 400, error {ErrorCode}). Check the API key and verified sending domain.",
                    providerName,
                    errorCode ?? "none");
                return new SendResult(SendStatus.Unavailable, "HTTP 400 (API key invalid)");
            }

            return MailHttpHelpers.MapHttpStatus(status, errorCode, providerName, logger);
        }

        private static bool IsBadApiKeyError(string? code, string? message) =>
            string.Equals(code, "validation_error", StringComparison.OrdinalIgnoreCase)
            && message is not null
            && message.Contains("API key is invalid", StringComparison.OrdinalIgnoreCase);
    }
}
