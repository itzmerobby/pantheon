using Microsoft.Extensions.DependencyInjection;
using Pantheon.AspNet;
using Pantheon.Mail;
using Pantheon.Mail.Composite;
using Xunit;

namespace Pantheon.Mail.Composite.Tests;

public sealed class CompositeMailModuleTests
{
    private static readonly EmailMessage Message =
        new("user@example.com", "Reset password", "<p>Reset</p>");

    [Theory]
    [InlineData(SendStatus.Unavailable, SendStatus.Sent, SendStatus.Sent, 2)]
    [InlineData(SendStatus.Unknown, SendStatus.Rejected, SendStatus.Rejected, 2)]
    [InlineData(SendStatus.Rejected, SendStatus.Sent, SendStatus.Rejected, 1)]
    public async Task CompositeMailModule_ComposesProvidersInRegistrationOrder(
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
        new CompositeMailModule().ConfigureBuilder(builder);

        using var services = builder.Services.BuildServiceProvider();
        var sender = services.GetRequiredService<IMailSender>();

        var result = await sender.SendAsync(Message);

        Assert.IsType<CompositeEmailProvider>(sender);
        Assert.Equal(expectedStatus, result.Status);
        Assert.Equal(expectedMessages, firstProvider.Messages.Count + secondProvider.Messages.Count);
        Assert.Single(firstProvider.Messages);
        Assert.Equal(expectedMessages == 2 ? 1 : 0, secondProvider.Messages.Count);
    }

    [Fact]
    public void CompositeMailModule_DeclaresMailModuleDependency()
    {
        Assert.Contains(typeof(MailModule), new CompositeMailModule().Dependencies);
    }

    [Fact]
    public void MailModule_DoesNotRegisterMailSender()
    {
        var builder = ModularWebApplication.CreateBuilder([]);
        new MailModule().ConfigureBuilder(builder);

        using var services = builder.Services.BuildServiceProvider();

        Assert.Null(services.GetService<IMailSender>());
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
    public async Task CompositeModuleReturnsUnavailableWhenNoProvidersAreRegistered()
    {
        var builder = ModularWebApplication.CreateBuilder([]);
        new MailModule().ConfigureBuilder(builder);
        new CompositeMailModule().ConfigureBuilder(builder);

        using var services = builder.Services.BuildServiceProvider();
        var sender = services.GetRequiredService<IMailSender>();

        var result = await sender.SendAsync(Message);

        Assert.Equal(SendStatus.Unavailable, result.Status);
        Assert.Equal("No email providers configured", result.Detail);
    }
}
