using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pantheon.Data;
using Pantheon.Data.PostgreSQL;
using Pantheon;
using Pantheon.DependencyInjection;
using Xunit;

namespace Pantheon.Data.PostgreSQL.Tests
{
    public sealed class PostgreSQLDatabaseModuleTests
    {
        [Fact]
        public void ConfigureBuilder_RegistersContextWithPostgreSqlProvider()
        {
            var builder = DependencyInjectionApplicationBuilder.CreateBuilder([]);
            var module = new PostgreSQLDatabaseModule<TestDbContext>();
            var application =
                new ModularApplication<DependencyInjectionApplication, DependencyInjectionApplicationBuilder>(builder);

            application.AddModule<PostgreSQLDatabaseModule<TestDbContext>, DatabaseFluentConfiguration>(
                () => module,
                configuration => configuration.UseConnectionString(
                    "Host=localhost;Database=pantheon;Username=pantheon;Password=pantheon"));
            module.ConfigureBuilder(builder);
            using var app = builder.Build();

            var context = app.Services.GetRequiredService<TestDbContext>();

            Assert.Equal("Npgsql.EntityFrameworkCore.PostgreSQL", context.Database.ProviderName);
        }

        private sealed class TestDbContext(DbContextOptions<TestDbContext> options) : DbContext(options);
    }
}
