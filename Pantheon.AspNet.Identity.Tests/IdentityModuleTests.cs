using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace Pantheon.AspNet.Identity.Tests;

public sealed class IdentityModuleTests
{
    [Fact]
    public void ConfigureBuilder_RegistersIdentityCoreServices()
    {
        var builder = ModularWebApplication.CreateBuilder([]);
        var module = new IdentityModule<TestUser>();
        module.FluentConfiguration.ConfigureIdentity(
                options => options.Password.RequireDigit = false)
            .ConfigureAuthentication(
                options => options.DefaultChallengeScheme = "test-challenge")
            .ConfigureApplicationCookie(
                options => options.Cookie.Name = "test-identity")
            .ConfigureAuthorization(
                options => options.AddPolicy(
                    "test-policy",
                    policy => policy.RequireAuthenticatedUser()));

        module.ConfigureBuilder(builder);

        using var app = builder.Build();
        var identityOptions = app.Services.GetRequiredService<IOptions<IdentityOptions>>().Value;
        var authenticationOptions =
            app.Services.GetRequiredService<IOptions<AuthenticationOptions>>().Value;
        var cookieOptions = app.Services
            .GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(IdentityConstants.ApplicationScheme);
        var authorizationOptions =
            app.Services.GetRequiredService<IOptions<AuthorizationOptions>>().Value;

        Assert.False(identityOptions.Password.RequireDigit);
        Assert.Equal("test-challenge", authenticationOptions.DefaultChallengeScheme);
        Assert.Equal("test-identity", cookieOptions.Cookie.Name);
        Assert.NotNull(authorizationOptions.GetPolicy("test-policy"));
    }

    [Fact]
    public void ConfigureBuilder_RejectsNullBuilder()
    {
        var module = new IdentityModule<TestUser>();

        Assert.Throws<ArgumentNullException>(() => module.ConfigureBuilder(null!));
    }

    private sealed class TestUser;
}
