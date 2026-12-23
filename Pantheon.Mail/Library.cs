using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Pantheon.Mail
{
    /// <summary>
    /// An email with HTML content and optional plain-text content.
    /// </summary>
    public sealed record EmailMessage(string To, string Subject, string Html, string? Text = null);

    /// <summary>
    /// The outcome of an email send operation.
    /// </summary>
    public enum SendStatus
    {
        Sent,
        Rejected,
        Unavailable,
        Unknown
    }

    /// <summary>
    /// The result returned by an email provider.
    /// </summary>
    public sealed record SendResult(SendStatus Status, string? Detail = null);

    /// <summary>
    /// Sends an email through one provider.
    /// </summary>
    public interface IEmailProvider
    {
        /// <summary>Gets the provider name.</summary>
        string Name { get; }

        /// <summary>Sends the email.</summary>
        Task<SendResult> SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// Sends email using the providers registered with <see cref="MailModule"/>.
    /// </summary>
    public interface IMailSender
    {
        /// <summary>Sends the email.</summary>
        Task<SendResult> SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// Tries registered providers in registration order. Unavailable and unknown
    /// outcomes continue to the next provider; sent and rejected outcomes stop.
    /// </summary>
    public sealed class CompositeEmailProvider : IMailSender
    {
        private readonly IReadOnlyList<IEmailProvider> providers;

        /// <summary>Creates a sender over the supplied providers.</summary>
        public CompositeEmailProvider(IEnumerable<IEmailProvider> providers)
        {
            ArgumentNullException.ThrowIfNull(providers);
            this.providers = providers.ToArray();
        }

        /// <inheritdoc />
        public async Task<SendResult> SendAsync(
            EmailMessage message,
            CancellationToken cancellationToken = default)
        {
            SendResult? lastResult = null;

            foreach (var provider in providers)
            {
                var result = await provider.SendAsync(message, cancellationToken);
                if (result.Status is SendStatus.Sent or SendStatus.Rejected)
                {
                    return result;
                }

                lastResult = result;
            }

            return lastResult ?? new SendResult(SendStatus.Unavailable, "No email providers configured");
        }
    }

    /// <summary>
    /// Registers the composite mail sender. Add provider modules after this module.
    /// </summary>
    public sealed class MailModule : IModule<IApplication, IApplicationBuilder<IApplication>>
    {
        /// <inheritdoc />
        public Type[] Dependencies => [];

        /// <inheritdoc />
        public void ConfigureBuilder(IApplicationBuilder<IApplication> builder)
        {
            ArgumentNullException.ThrowIfNull(builder);
            builder.Services.AddScoped<CompositeEmailProvider>();
            builder.Services.AddScoped<IMailSender>(
                services => services.GetRequiredService<CompositeEmailProvider>());
        }

        /// <inheritdoc />
        public void ConfigureApplication(IApplication app)
        {
        }
    }

    /// <summary>
    /// Atomically reserves provider send quota before sending.
    /// </summary>
    public interface IEmailQuotaStore
    {
        /// <summary>
        /// Reserves one send slot if the configured daily and monthly limits allow it.
        /// </summary>
        Task<bool> TryReserveAsync(
            string providerName,
            int? dailyLimit,
            int? monthlyLimit,
            CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// Decorates a provider with conservative daily and monthly quota reservations.
    /// Reservations are not released when sending fails.
    /// </summary>
    public sealed class QuotaEmailProvider : IEmailProvider
    {
        private readonly IEmailProvider innerProvider;
        private readonly IEmailQuotaStore quotaStore;
        private readonly int? dailyLimit;
        private readonly int? monthlyLimit;
        private readonly ILogger<QuotaEmailProvider> logger;

        /// <inheritdoc />
        public string Name => innerProvider.Name;

        /// <summary>Creates a quota-limited provider.</summary>
        public QuotaEmailProvider(
            IEmailProvider innerProvider,
            IEmailQuotaStore quotaStore,
            int? dailyLimit,
            int? monthlyLimit,
            ILogger<QuotaEmailProvider> logger)
        {
            this.innerProvider = innerProvider;
            this.quotaStore = quotaStore;
            this.dailyLimit = dailyLimit;
            this.monthlyLimit = monthlyLimit;
            this.logger = logger;
        }

        /// <inheritdoc />
        public async Task<SendResult> SendAsync(
            EmailMessage message,
            CancellationToken cancellationToken = default)
        {
            var isReserved = await quotaStore.TryReserveAsync(
                Name,
                dailyLimit,
                monthlyLimit,
                cancellationToken);
            if (!isReserved)
            {
                logger.LogWarning("Email quota exhausted for provider {Provider}", Name);
                return new SendResult(SendStatus.Unavailable, "Quota exhausted");
            }

            return await innerProvider.SendAsync(message, cancellationToken);
        }
    }

    /// <summary>
    /// In-memory provider for tests and local development. It never sends real email.
    /// </summary>
    public sealed class FakeEmailProvider : IEmailProvider
    {
        private readonly Queue<SendResult> queuedResults = new();
        private SendResult defaultResult = new(SendStatus.Sent);

        /// <inheritdoc />
        public string Name { get; init; } = "Fake";

        /// <summary>Gets the messages received by this provider.</summary>
        public List<EmailMessage> Messages { get; } = [];

        /// <summary>Gets or sets a result factory used when no result is queued.</summary>
        public Func<EmailMessage, SendResult>? ResultFactory { get; set; }

        /// <summary>Gets or sets the fallback send result.</summary>
        public SendResult DefaultResult
        {
            get => defaultResult;
            set => defaultResult = value;
        }

        /// <summary>Queues a result for the next send operation.</summary>
        public void EnqueueResult(SendResult result) => queuedResults.Enqueue(result);

        /// <inheritdoc />
        public Task<SendResult> SendAsync(
            EmailMessage message,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Messages.Add(message);

            if (queuedResults.Count > 0)
            {
                return Task.FromResult(queuedResults.Dequeue());
            }

            return Task.FromResult(ResultFactory?.Invoke(message) ?? defaultResult);
        }
    }

    internal static class MailHttpHelpers
    {
        public static async Task<string?> TryReadErrorCodeAsync(
            HttpResponseMessage response,
            CancellationToken cancellationToken)
        {
            try
            {
                await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
                using var document = await JsonDocument.ParseAsync(
                    stream,
                    cancellationToken: cancellationToken);
                if (document.RootElement.ValueKind == JsonValueKind.Object
                    && document.RootElement.TryGetProperty("code", out var code)
                    && code.ValueKind == JsonValueKind.String)
                {
                    return code.GetString();
                }
            }
            catch (JsonException)
            {
            }
            catch (IOException)
            {
            }

            return null;
        }

        public static SendResult MapHttpStatus(
            HttpStatusCode status,
            string? errorCode,
            string providerName,
            ILogger logger)
        {
            var code = string.IsNullOrWhiteSpace(errorCode) ? "none" : errorCode;
            var statusCode = (int)status;

            if (status == HttpStatusCode.TooManyRequests)
            {
                return new SendResult(SendStatus.Unavailable, $"HTTP {statusCode} ({code})");
            }

            if (statusCode >= 500)
            {
                return new SendResult(SendStatus.Unknown, $"HTTP {statusCode}");
            }

            if (status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                logger.LogError(
                    "Email provider {Provider} rejected authentication or sender domain (HTTP {Status}, error {ErrorCode}). Check the API key and verified sending domain.",
                    providerName,
                    statusCode,
                    code);
                return new SendResult(SendStatus.Unavailable, $"HTTP {statusCode} ({code})");
            }

            if (statusCode is >= 400 and < 500)
            {
                return new SendResult(SendStatus.Rejected, $"HTTP {statusCode} ({code})");
            }

            return new SendResult(SendStatus.Unknown, $"HTTP {statusCode}");
        }
    }
}
