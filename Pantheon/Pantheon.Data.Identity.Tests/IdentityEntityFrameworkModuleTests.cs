using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pantheon.AspNet;
using Pantheon.AspNet.Identity;
using Pantheon.Data.Identity;
using Xunit;

namespace Pantheon.Data.Identity.Tests;

public sealed class IdentityEntityFrameworkModuleTests
{
    [Fact]
    public void ConfigureBuilder_RegistersEntityFrameworkUserStore()
    {
        var builder = ModularWebApplication.CreateBuilder([]);
        builder.Services.AddDbContext<TestIdentityDbContext>(
            options => options.UseSqlite("Data Source=:memory:"));

        var identityModule = new IdentityModule<TestUser>();
        identityModule.ConfigureBuilder(builder);

        var module = new IdentityEntityFrameworkModule<TestUser, TestIdentityDbContext>();
        module.ConfigureBuilder(builder);

        using var app = builder.Build();

        Assert.IsAssignableFrom<IUserStore<TestUser>>(
            app.Services.GetRequiredService<IUserStore<TestUser>>());
    }

    private sealed class TestUser : IdentityUser;

    private sealed class TestIdentityDbContext(
        DbContextOptions<TestIdentityDbContext> options) : IdentityDbContext<TestUser>(options);
}
