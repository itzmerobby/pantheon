using Microsoft.Extensions.DependencyInjection;
using Pantheon.Mail;

namespace Pantheon.Mail.Composite
{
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
    /// Registers the composite mail sender by discovering <see cref="IEmailProvider"/>
    /// services through <c>GetServices&lt;IEmailProvider&gt;()</c>. Add provider
    /// modules before this module.
    /// </summary>
    public sealed class CompositeMailModule : IModule<IApplication, IApplicationBuilder<IApplication>>
    {
        /// <inheritdoc />
        public Type[] Dependencies => [typeof(MailModule)];

        /// <inheritdoc />
        public void ConfigureBuilder(IApplicationBuilder<IApplication> builder)
        {
            ArgumentNullException.ThrowIfNull(builder);
            builder.Services.AddScoped<CompositeEmailProvider>(services =>
                new CompositeEmailProvider(services.GetServices<IEmailProvider>()));
            builder.Services.AddScoped<IMailSender>(
                services => services.GetRequiredService<CompositeEmailProvider>());
        }

        /// <inheritdoc />
        public void ConfigureApplication(IApplication app)
        {
        }
    }
}
