using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Pantheon.AspNet;
using Pantheon.Mail;
using Xunit;

namespace Pantheon.Mail.Tests;

public sealed class MailModuleTests
{
    private static readonly EmailMessage Message =
        new("user@example.com", "Reset password", "<p>Reset</p>");

    [Theory]
    [InlineData(SendStatus.Unavailable, SendStatus.Sent, SendStatus.Sent, 2)]
    [InlineData(SendStatus.Unknown, SendStatus.Rejected, SendStatus.Rejected, 2)]
    [InlineData(SendStatus.Rejected, SendStatus.Sent, SendStatus.Rejected, 1)]
    public async Task MailModule_ComposesProvidersInRegistrationOrder(
        SendStatus firstStatus,
        SendStatus secondStatus,
        SendStatus expectedStatus,
        int expectedMessages)
    {
        var firstProvider = new FakeEmailProvider
        {
            Name = "First",
            DefaultResult = new SendResult(firstStatus)
        };
        var secondProvider = new FakeEmailProvider
        {
            Name = "Second",
            DefaultResult = new SendResult(secondStatus)
        };
        var builder = ModularWebApplication.CreateBuilder([]);
        new MailModule().ConfigureBuilder(builder);
        builder.Services.AddSingleton<IEmailProvider>(firstProvider);
        builder.Services.AddSingleton<IEmailProvider>(secondProvider);

        using var services = builder.Services.BuildServiceProvider();
        var sender = services.GetRequiredService<IMailSender>();

        var result = await sender.SendAsync(Message);

        Assert.Equal(expectedStatus, result.Status);
        Assert.Equal(expectedMessages, firstProvider.Messages.Count + secondProvider.Messages.Count);
        Assert.Single(firstProvider.Messages);
        Assert.Equal(expectedMessages == 2 ? 1 : 0, secondProvider.Messages.Count);
    }

    [Fact]
    public async Task CompositeReturnsUnavailableWhenNoProvidersAreRegistered()
    {
        var composite = new CompositeEmailProvider([]);

        var result = await composite.SendAsync(Message);

        Assert.Equal(SendStatus.Unavailable, result.Status);
        Assert.Equal("No email providers configured", result.Detail);
    }

    [Fact]
    public async Task QuotaProviderDoesNotSendWhenReservationFails()
    {
        var inner = new FakeEmailProvider();
        var quotaProvider = new QuotaEmailProvider(
            inner,
            new RejectingEmailQuotaStore(),
            dailyLimit: 2,
            monthlyLimit: 10,
            NullLogger<QuotaEmailProvider>.Instance);

        var result = await quotaProvider.SendAsync(Message);

        Assert.Equal(SendStatus.Unavailable, result.Status);
        Assert.Empty(inner.Messages);
    }

    private sealed class RejectingEmailQuotaStore : IEmailQuotaStore
    {
        public Task<bool> TryReserveAsync(
            string providerName,
            int? dailyLimit,
            int? monthlyLimit,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(false);
    }
}
