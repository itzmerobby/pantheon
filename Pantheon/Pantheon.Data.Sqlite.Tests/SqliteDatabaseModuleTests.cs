using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pantheon.Data;
using Pantheon.Data.Sqlite;
using Pantheon;
using Pantheon.DependencyInjection;
using Xunit;

namespace Pantheon.Data.Sqlite.Tests
{
    public sealed class SqliteDatabaseModuleTests
    {
        [Fact]
        public void ConfigureBuilder_RegistersContextWithSqliteProvider()
        {
            var builder = DependencyInjectionApplicationBuilder.CreateBuilder([]);
            var module = new SqliteDatabaseModule<TestDbContext>();
            var application =
                new ModularApplication<DependencyInjectionApplication, DependencyInjectionApplicationBuilder>(builder);

            application.AddModule<SqliteDatabaseModule<TestDbContext>, DatabaseFluentConfiguration>(
                () => module,
                configuration => configuration.UseConnectionString("Data Source=:memory:"));
            module.ConfigureBuilder(builder);
            using var app = builder.Build();

            var context = app.Services.GetRequiredService<TestDbContext>();

            Assert.Equal("Microsoft.EntityFrameworkCore.Sqlite", context.Database.ProviderName);
        }

        private sealed class TestDbContext(DbContextOptions<TestDbContext> options) : DbContext(options);
    }
}
