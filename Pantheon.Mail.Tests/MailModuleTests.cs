using Microsoft.Extensions.Logging.Abstractions;
using Pantheon.Mail;
using Xunit;

namespace Pantheon.Mail.Tests;

public sealed class MailModuleTests
{
    private static readonly EmailMessage Message =
        new("user@example.com", "Reset password", "<p>Reset</p>");

    [Fact]
    public void MailModuleHasNoDependencies()
    {
        Assert.Empty(new MailModule().Dependencies);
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
