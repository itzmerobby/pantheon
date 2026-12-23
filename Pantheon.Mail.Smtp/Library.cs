using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Pantheon.Mail;

namespace Pantheon.Mail.Smtp
{
    /// <summary>
    /// Configuration for the SMTP provider module.
    /// </summary>
    public sealed class SmtpMailFluentConfiguration
    {
        /// <summary>Gets the SMTP server host.</summary>
        public string? Host { get; private set; }

        /// <summary>Gets the SMTP server port.</summary>
        public int Port { get; private set; } = 25;

        /// <summary>Gets whether SSL is enabled.</summary>
        public bool EnableSsl { get; private set; }

        /// <summary>Gets the sender email address.</summary>
        public string? SenderAddress { get; private set; }

        /// <summary>Gets the optional sender display name.</summary>
        public string? SenderName { get; private set; }

        private string? username;
        private string? password;

        internal NetworkCredential? Credentials =>
            username is null ? null : new NetworkCredential(username, password);

        /// <summary>Sets the SMTP server host and port.</summary>
        public SmtpMailFluentConfiguration UseSmtpServer(string host, int port = 25)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(host);
            if (port is < 1 or > 65535)
            {
                throw new ArgumentOutOfRangeException(nameof(port));
            }

            Host = host;
            Port = port;
            return this;
        }

        /// <summary>Sets whether STARTTLS is required.</summary>
        public SmtpMailFluentConfiguration UseStartTls(bool enabled = true)
        {
            EnableSsl = enabled;
            return this;
        }

        /// <summary>Sets optional SMTP username and password credentials.</summary>
        public SmtpMailFluentConfiguration UseCredentials(string username, string password)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(username);
            ArgumentNullException.ThrowIfNull(password);
            this.username = username;
            this.password = password;
            return this;
        }

        /// <summary>Sets the sender email address and optional display name.</summary>
        public SmtpMailFluentConfiguration UseSender(string address, string? name = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(address);
            if (name is not null)
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(name);
            }

            _ = new MailAddress(address, name);
            SenderAddress = address;
            SenderName = name;
            return this;
        }
    }

    /// <summary>
    /// Registers an SMTP email provider. Add <see cref="MailModule"/> first.
    /// </summary>
    public sealed class SmtpMailModule :
        IConfigurableModule<IApplication, IApplicationBuilder<IApplication>, SmtpMailFluentConfiguration>
    {
        /// <inheritdoc />
        public SmtpMailFluentConfiguration FluentConfiguration { get; } = new();

        /// <inheritdoc />
        public Type[] Dependencies => [typeof(MailModule)];

        /// <inheritdoc />
        public void ConfigureBuilder(IApplicationBuilder<IApplication> builder)
        {
            ArgumentNullException.ThrowIfNull(builder);
            var host = FluentConfiguration.Host;
            if (host is null)
            {
                throw new InvalidOperationException("An SMTP server must be configured.");
            }

            var senderAddress = FluentConfiguration.SenderAddress;
            if (senderAddress is null)
            {
                throw new InvalidOperationException("An SMTP sender address must be configured.");
            }

            builder.Services.AddTransient<IEmailProvider>(_ =>
                new SmtpEmailProvider(
                    host,
                    FluentConfiguration.Port,
                    senderAddress,
                    FluentConfiguration.SenderName,
                    FluentConfiguration.EnableSsl,
                    FluentConfiguration.Credentials));
        }

        /// <inheritdoc />
        public void ConfigureApplication(IApplication app)
        {
        }
    }

    /// <summary>
    /// Sends email using an SMTP server.
    /// </summary>
    public sealed class SmtpEmailProvider : IEmailProvider
    {
        /// <summary>The provider type name.</summary>
        public const string ProviderType = "SMTP";

        private readonly string host;
        private readonly int port;
        private readonly MailAddress sender;
        private readonly bool enableSsl;
        private readonly NetworkCredential? credentials;

        /// <inheritdoc />
        public string Name => ProviderType;

        /// <summary>Creates an SMTP provider.</summary>
        public SmtpEmailProvider(
            string host,
            int port,
            string senderAddress,
            string? senderName = null,
            bool useStartTls = false,
            NetworkCredential? credentials = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(host);
            if (port is < 1 or > 65535)
            {
                throw new ArgumentOutOfRangeException(nameof(port));
            }

            ArgumentException.ThrowIfNullOrWhiteSpace(senderAddress);
            if (senderName is not null)
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(senderName);
            }

            this.sender = new MailAddress(senderAddress, senderName);

            this.host = host;
            this.port = port;
            this.enableSsl = useStartTls;
            this.credentials = credentials is null
                ? null
                : new NetworkCredential(
                    credentials.UserName,
                    credentials.Password,
                    credentials.Domain);
        }

        /// <inheritdoc />
        public async Task<SendResult> SendAsync(
            EmailMessage message,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(message);
            cancellationToken.ThrowIfCancellationRequested();

            using var mailMessage = new MailMessage
            {
                From = sender,
                Subject = message.Subject,
                SubjectEncoding = Encoding.UTF8,
                BodyEncoding = Encoding.UTF8
            };

            try
            {
                mailMessage.To.Add(new MailAddress(message.To));
                if (message.Text is not null)
                {
                    mailMessage.AlternateViews.Add(
                        AlternateView.CreateAlternateViewFromString(
                            message.Text,
                            Encoding.UTF8,
                            MediaTypeNames.Text.Plain));
                }

                mailMessage.AlternateViews.Add(
                    AlternateView.CreateAlternateViewFromString(
                        message.Html,
                        Encoding.UTF8,
                        MediaTypeNames.Text.Html));

                using var smtpClient = new SmtpClient(host, port)
                {
                    DeliveryMethod = SmtpDeliveryMethod.Network,
                    EnableSsl = enableSsl,
                    Credentials = credentials
                };
                await smtpClient.SendMailAsync(mailMessage, cancellationToken);
                return new SendResult(SendStatus.Sent);
            }
            catch (FormatException)
            {
                return new SendResult(SendStatus.Rejected, "Invalid email address");
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (OperationCanceledException)
            {
                return new SendResult(SendStatus.Unknown, "SMTP operation timed out");
            }
            catch (SmtpException exception)
            {
                return MapSmtpError(exception);
            }
        }

        private static SendResult MapSmtpError(SmtpException exception)
        {
            var statusCode = (int)exception.StatusCode;
            if (statusCode is >= 400 and < 500 or 530 or 535)
            {
                return new SendResult(SendStatus.Unavailable, $"SMTP {statusCode}");
            }

            if (statusCode is >= 500 and < 600)
            {
                return new SendResult(SendStatus.Rejected, $"SMTP {statusCode}");
            }

            return new SendResult(SendStatus.Unknown, "SMTP send failed");
        }
    }
}
