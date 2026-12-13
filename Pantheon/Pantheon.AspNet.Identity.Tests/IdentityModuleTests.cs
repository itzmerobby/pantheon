using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Pantheon.AspNet;
using Pantheon.AspNet.Identity;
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
            options => options.Password.RequireDigit = false);

        module.ConfigureBuilder(builder);

        using var app = builder.Build();
        var identityOptions = app.Services.GetRequiredService<IOptions<IdentityOptions>>().Value;
        Assert.False(identityOptions.Password.RequireDigit);
    }

    [Fact]
    public void ConfigureBuilder_RejectsNullBuilder()
    {
        var module = new IdentityModule<TestUser>();

        Assert.Throws<ArgumentNullException>(() => module.ConfigureBuilder(null!));
    }

    private sealed class TestUser;
}
