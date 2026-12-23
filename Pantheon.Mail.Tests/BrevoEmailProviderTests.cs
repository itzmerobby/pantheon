using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Pantheon.AspNet;
using Pantheon.Mail;
using Pantheon.Mail.Brevo;
using Xunit;

namespace Pantheon.Mail.Tests;

public sealed class BrevoEmailProviderTests
{
    private static readonly EmailMessage Message =
        new("user@example.com", "Reset password", "<p>Reset</p>", "Reset");

    [Fact]
    public async Task SendsBrevoPayloadWithApiKeyAndOptionalText()
    {
        string? capturedHost = null;
        string? capturedApiKey = null;
        string? capturedAccept = null;
        string? capturedPayload = null;
        var handler = new StubHttpMessageHandler(async (request, cancellationToken) =>
        {
            capturedHost = request.RequestUri?.Host;
            capturedApiKey = request.Headers.GetValues("api-key").Single();
            capturedAccept = request.Headers.Accept.Single().MediaType;
            capturedPayload = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        var provider = CreateProvider(handler);

        var result = await provider.SendAsync(Message);

        Assert.Equal(SendStatus.Sent, result.Status);
        Assert.Equal("api.brevo.com", capturedHost);
        Assert.Equal("secret-key", capturedApiKey);
        Assert.Equal("application/json", capturedAccept);
        using var payload = JsonDocument.Parse(capturedPayload!);
        Assert.Equal("noreply@example.com", payload.RootElement.GetProperty("sender").GetProperty("email").GetString());
        Assert.Equal("user@example.com", payload.RootElement.GetProperty("to")[0].GetProperty("email").GetString());
        Assert.Equal("Reset", payload.RootElement.GetProperty("textContent").GetString());
    }

    [Fact]
    public async Task MapsProviderCreditsFailureToUnavailableWithoutReturningRawBody()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest)
            {
                Content = new StringContent(
                    """{"code":"not_enough_credits","message":"provider response should not escape"}""")
            }));
        var provider = CreateProvider(handler);

        var result = await provider.SendAsync(Message);

        Assert.Equal(SendStatus.Unavailable, result.Status);
        Assert.DoesNotContain("provider response", result.Detail);
    }

    [Fact]
    public async Task RethrowsCallerCancellation()
    {
        var handler = new StubHttpMessageHandler(async (_, cancellationToken) =>
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        var provider = CreateProvider(handler);
        using var cancellationSource = new CancellationTokenSource();
        cancellationSource.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => provider.SendAsync(Message, cancellationSource.Token));
    }

    [Fact]
    public void ModuleRegistersMultipleProvidersInConfigurationOrder()
    {
        var builder = ModularWebApplication.CreateBuilder([]);
        new MailModule().ConfigureBuilder(builder);
        var module = new BrevoMailModule();
        module.FluentConfiguration
            .AddProvider("first-key", "first@example.com", "First")
            .AddProvider("second-key", "second@example.com", "Second");
        module.ConfigureBuilder(builder);

        using var services = builder.Services.BuildServiceProvider();
        var providerNames = services.GetServices<IEmailProvider>().Select(provider => provider.Name);

        Assert.Equal([ "First", "Second" ], providerNames);
        Assert.Contains(typeof(MailModule), module.Dependencies);
    }

    private static BrevoEmailProvider CreateProvider(HttpMessageHandler handler) =>
        new(
            new HttpClient(handler),
            "secret-key",
            "noreply@example.com",
            NullLogger<BrevoEmailProvider>.Instance);
}
