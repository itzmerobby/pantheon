using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pantheon.Data;
using Pantheon.Data.Sqlite;
using Pantheon;
using Pantheon.AspNet;
using Xunit;

namespace Pantheon.Data.Sqlite.Tests
{
    public sealed class SqliteDatabaseModuleTests
    {
        [Fact]
        public void ConfigureBuilder_RegistersContextWithSqliteProvider()
        {
            var builder = ModularWebApplication.CreateBuilder([]);
            var module = new SqliteDatabaseModule<TestDbContext>();
            module.FluentConfiguration.UseConnectionString("Data Source=:memory:");
            module.ConfigureBuilder(builder);
            using var app = builder.Build();

            var context = app.Services.GetRequiredService<TestDbContext>();

            Assert.Equal("Microsoft.EntityFrameworkCore.Sqlite", context.Database.ProviderName);
        }

        private sealed class TestDbContext(DbContextOptions<TestDbContext> options) : DbContext(options);
    }
}
