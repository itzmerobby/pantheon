using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Pantheon.AspNet;
using Pantheon.AspNet.Identity;
using Pantheon.AspNet.Identity.MailIntegration;
using Pantheon.Mail;
using Xunit;

namespace Pantheon.AspNet.Identity.MailIntegration.Tests;

public sealed class IdentityMailSenderTests
{
    [Fact]
    public async Task ConfirmationEmailEncodesLinkInHtmlAndIncludesPlainText()
    {
        var mailSender = new RecordingMailSender();
        var sender = new IdentityMailSender<TestUser>(
            mailSender,
            NullLogger<IdentityMailSender<TestUser>>.Instance);
        const string confirmationLink = "https://example.com/confirm?code=a&returnUrl=<script>";

        await sender.SendConfirmationLinkAsync(new TestUser(), "user@example.com", confirmationLink);

        var message = Assert.Single(mailSender.Messages);
        Assert.Equal("Confirm your email", message.Subject);
        Assert.Contains("&amp;", message.Html);
        Assert.Contains("&lt;script&gt;", message.Html);
        Assert.DoesNotContain("<script>", message.Html);
        Assert.Equal($"Please confirm your account: {confirmationLink}", message.Text);
    }

    [Fact]
    public async Task FailedMailResultThrowsWithoutIncludingProviderDetails()
    {
        var mailSender = new RecordingMailSender
        {
            Result = new SendResult(SendStatus.Unavailable, "sensitive provider detail")
        };
        var sender = new IdentityMailSender<TestUser>(
            mailSender,
            NullLogger<IdentityMailSender<TestUser>>.Instance);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => sender.SendEmailAsync("user@example.com", "Subject", "<p>Body</p>"));

        Assert.Equal("Failed to send authentication email (Unavailable).", exception.Message);
        Assert.DoesNotContain("sensitive provider detail", exception.Message);
    }

    [Fact]
    public void IntegrationModuleRegistersOneAdapterForBothIdentityInterfaces()
    {
        var builder = ModularWebApplication.CreateBuilder([]);
        new IdentityModule<TestUser>().ConfigureBuilder(builder);
        new MailModule().ConfigureBuilder(builder);
        new IdentityMailIntegrationModule<TestUser>().ConfigureBuilder(builder);
        builder.Services.AddScoped<IMailSender, RecordingMailSender>();

        using var services = builder.Services.BuildServiceProvider();
        using var scope = services.CreateScope();

        var legacySender = scope.ServiceProvider.GetRequiredService<IEmailSender>();
        var genericSender =
            scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.Identity.IEmailSender<TestUser>>();

        Assert.Same(legacySender, genericSender);
        Assert.Contains(typeof(IdentityModule<TestUser>), new IdentityMailIntegrationModule<TestUser>().Dependencies);
        Assert.Contains(typeof(MailModule), new IdentityMailIntegrationModule<TestUser>().Dependencies);
    }

    private sealed class TestUser;

    private sealed class RecordingMailSender : IMailSender
    {
        public List<EmailMessage> Messages { get; } = [];

        public SendResult Result { get; init; } = new(SendStatus.Sent);

        public Task<SendResult> SendAsync(
            EmailMessage message,
            CancellationToken cancellationToken = default)
        {
            Messages.Add(message);
            return Task.FromResult(Result);
        }
    }
}
