using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Pantheon.AspNet;
using Pantheon.AspNet.Identity;
using Pantheon.Mail;

namespace Pantheon.AspNet.Identity.MailIntegration
{
    /// <summary>
    /// Registers the Pantheon.Mail sender as the ASP.NET Core Identity email sender.
    /// </summary>
    /// <typeparam name="TUser">The Identity user type.</typeparam>
    public sealed class IdentityMailIntegrationModule<TUser> :
        IModule<ModularWebApplication, ModularWebApplicationBuilder>
        where TUser : class
    {
        /// <inheritdoc />
        public Type[] Dependencies => [typeof(IdentityModule<TUser>), typeof(MailModule)];

        /// <inheritdoc />
        public void ConfigureBuilder(ModularWebApplicationBuilder builder)
        {
            ArgumentNullException.ThrowIfNull(builder);

            builder.Services.AddScoped<IdentityMailSender<TUser>>();
            builder.Services.AddScoped<IEmailSender>(
                services => services.GetRequiredService<IdentityMailSender<TUser>>());
            builder.Services.AddScoped<Microsoft.AspNetCore.Identity.IEmailSender<TUser>>(
                services => services.GetRequiredService<IdentityMailSender<TUser>>());
        }

        /// <inheritdoc />
        public void ConfigureApplication(ModularWebApplication app)
        {
        }
    }

    /// <summary>
    /// Adapts <see cref="IMailSender"/> to ASP.NET Core Identity email sender contracts.
    /// </summary>
    /// <typeparam name="TUser">The Identity user type.</typeparam>
    public sealed class IdentityMailSender<TUser> : IEmailSender, Microsoft.AspNetCore.Identity.IEmailSender<TUser>
        where TUser : class
    {
        private readonly IMailSender mailSender;
        private readonly ILogger<IdentityMailSender<TUser>> logger;

        /// <summary>Creates an Identity mail sender adapter.</summary>
        public IdentityMailSender(
            IMailSender mailSender,
            ILogger<IdentityMailSender<TUser>> logger)
        {
            this.mailSender = mailSender;
            this.logger = logger;
        }

        /// <inheritdoc />
        public Task SendEmailAsync(string email, string subject, string htmlMessage) =>
            SendAsync(email, subject, htmlMessage);

        /// <inheritdoc />
        public Task SendConfirmationLinkAsync(TUser user, string email, string confirmationLink)
        {
            var safeLink = HtmlEncoder.Default.Encode(confirmationLink);
            return SendAsync(
                email,
                "Confirm your email",
                $"Please confirm your account by <a href=\"{safeLink}\">clicking here</a>.",
                $"Please confirm your account: {confirmationLink}");
        }

        /// <inheritdoc />
        public Task SendPasswordResetLinkAsync(TUser user, string email, string resetLink)
        {
            var safeLink = HtmlEncoder.Default.Encode(resetLink);
            return SendAsync(
                email,
                "Reset your password",
                $"Please reset your password by <a href=\"{safeLink}\">clicking here</a>.",
                $"Please reset your password: {resetLink}");
        }

        /// <inheritdoc />
        public Task SendPasswordResetCodeAsync(TUser user, string email, string resetCode)
        {
            var safeCode = HtmlEncoder.Default.Encode(resetCode);
            return SendAsync(
                email,
                "Reset your password",
                $"Your password reset code is: {safeCode}",
                $"Your password reset code is: {resetCode}");
        }

        private async Task SendAsync(string email, string subject, string html, string? text = null)
        {
            var result = await mailSender.SendAsync(new EmailMessage(email, subject, html, text));
            if (result.Status == SendStatus.Sent)
            {
                return;
            }

            logger.LogError(
                "Failed to send authentication email: status {Status}",
                result.Status);
            throw new InvalidOperationException(
                $"Failed to send authentication email ({result.Status}).");
        }
    }
}
