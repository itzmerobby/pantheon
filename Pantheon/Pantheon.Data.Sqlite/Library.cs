using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pantheon.Data;
using Pantheon;
using Pantheon.DependencyInjection;

namespace Pantheon.Data.Sqlite
{
    /// <summary>
    /// Registers an EF Core DbContext configured for SQLite.
    /// </summary>
    /// <typeparam name="TDbContext">The DbContext to register.</typeparam>
    public sealed class SqliteDatabaseModule<TDbContext> :
        IConfigurableModule<
            DependencyInjectionApplication,
            DependencyInjectionApplicationBuilder,
            DatabaseFluentConfiguration>
        where TDbContext : DbContext
    {
        /// <inheritdoc />
        public DatabaseFluentConfiguration FluentConfiguration { get; } = new();

        /// <inheritdoc />
        public Type[] Dependencies => [];

        /// <inheritdoc />
        public void ConfigureBuilder(DependencyInjectionApplicationBuilder builder)
        {
            ArgumentNullException.ThrowIfNull(builder);

            var connectionString = FluentConfiguration.ConnectionString
                ?? throw new InvalidOperationException(
                    $"A connection string was not configured for SQLite DbContext '{typeof(TDbContext).FullName}'.");

            builder.Services.AddDbContext<TDbContext>(options =>
            {
                options.UseSqlite(connectionString);
                FluentConfiguration.OptionsConfiguration?.Invoke(options);
            });
        }

        /// <inheritdoc />
        public void ConfigureApplication(DependencyInjectionApplication app)
        {
        }
    }
}
