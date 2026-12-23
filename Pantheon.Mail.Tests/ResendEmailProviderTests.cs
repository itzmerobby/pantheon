using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Pantheon.AspNet;
using Pantheon.Mail;
using Pantheon.Mail.Resend;
using Xunit;

namespace Pantheon.Mail.Tests;

public sealed class ResendEmailProviderTests
{
    private static readonly EmailMessage Message =
        new("user@example.com", "Reset password", "<p>Reset</p>");

    [Fact]
    public async Task SendsResendPayloadWithBearerAuthentication()
    {
        string? capturedHost = null;
        AuthenticationHeaderValue? capturedAuthorization = null;
        string? capturedPayload = null;
        var handler = new StubHttpMessageHandler(async (request, cancellationToken) =>
        {
            capturedHost = request.RequestUri?.Host;
            capturedAuthorization = request.Headers.Authorization;
            capturedPayload = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        var provider = CreateProvider(handler);

        var result = await provider.SendAsync(Message);

        Assert.Equal(SendStatus.Sent, result.Status);
        Assert.Equal("api.resend.com", capturedHost);
        Assert.Equal(
            new AuthenticationHeaderValue("Bearer", "secret-key"),
            capturedAuthorization);
        using var payload = JsonDocument.Parse(capturedPayload!);
        Assert.Equal("noreply@example.com", payload.RootElement.GetProperty("from").GetString());
        Assert.Equal("user@example.com", payload.RootElement.GetProperty("to")[0].GetString());
        Assert.False(payload.RootElement.TryGetProperty("text", out _));
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, """{"name":"rate_limit_exceeded"}""", SendStatus.Unavailable)]
    [InlineData(HttpStatusCode.BadRequest, """{"name":"validation_error","message":"Invalid recipient"}""", SendStatus.Rejected)]
    [InlineData(HttpStatusCode.BadRequest, """{"name":"validation_error","message":"API key is invalid"}""", SendStatus.Unavailable)]
    [InlineData(HttpStatusCode.InternalServerError, """{"name":"application_error"}""", SendStatus.Unknown)]
    public async Task MapsHttpErrors(
        HttpStatusCode status,
        string responseBody,
        SendStatus expectedStatus)
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(responseBody)
            }));
        var provider = CreateProvider(handler);

        var result = await provider.SendAsync(Message);

        Assert.Equal(expectedStatus, result.Status);
        Assert.DoesNotContain("API key is invalid", result.Detail);
        Assert.DoesNotContain("Invalid recipient", result.Detail);
    }

    [Fact]
    public void ModuleRegistersMultipleProvidersInConfigurationOrder()
    {
        var builder = ModularWebApplication.CreateBuilder([]);
        new MailModule().ConfigureBuilder(builder);
        var module = new ResendMailModule();
        module.FluentConfiguration
            .AddProvider("first-key", "first@example.com", "First")
            .AddProvider("second-key", "second@example.com", "Second");
        module.ConfigureBuilder(builder);

        using var services = builder.Services.BuildServiceProvider();
        var providerNames = services.GetServices<IEmailProvider>().Select(provider => provider.Name);

        Assert.Equal([ "First", "Second" ], providerNames);
        Assert.Contains(typeof(MailModule), module.Dependencies);
    }

    private static ResendEmailProvider CreateProvider(HttpMessageHandler handler) =>
        new(
            new HttpClient(handler),
            "secret-key",
            "noreply@example.com",
            NullLogger<ResendEmailProvider>.Instance);
}
