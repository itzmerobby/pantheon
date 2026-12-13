using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pantheon.Data;
using Pantheon.Data.PostgreSQL;
using Pantheon;
using Pantheon.AspNet;
using Xunit;

namespace Pantheon.Data.PostgreSQL.Tests
{
    public sealed class PostgreSQLDatabaseModuleTests
    {
        [Fact]
        public void ConfigureBuilder_RegistersContextWithPostgreSqlProvider()
        {
            var builder = ModularWebApplication.CreateBuilder([]);
            var module = new PostgreSQLDatabaseModule<TestDbContext>();
            module.FluentConfiguration.UseConnectionString(
                "Host=localhost;Database=pantheon;Username=pantheon;Password=pantheon");
            module.ConfigureBuilder(builder);
            using var app = builder.Build();

            var context = app.Services.GetRequiredService<TestDbContext>();

            Assert.Equal("Npgsql.EntityFrameworkCore.PostgreSQL", context.Database.ProviderName);
        }

        private sealed class TestDbContext(DbContextOptions<TestDbContext> options) : DbContext(options);
    }
}
