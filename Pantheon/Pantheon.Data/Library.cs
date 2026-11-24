using Microsoft.EntityFrameworkCore;

namespace Pantheon.Data
{
    /// <summary>
    /// Provider-neutral EF Core configuration shared by Pantheon database modules.
    /// </summary>
    public sealed class DatabaseFluentConfiguration
    {
        /// <summary>Gets the configured database connection string, if one was supplied.</summary>
        public string? ConnectionString { get; private set; }

        /// <summary>Gets additional EF Core options configuration.</summary>
        public Action<DbContextOptionsBuilder>? OptionsConfiguration { get; private set; }

        /// <summary>Sets the connection string used by the database module.</summary>
        /// <param name="connectionString">The provider-specific connection string.</param>
        /// <returns>This configuration.</returns>
        public DatabaseFluentConfiguration UseConnectionString(string connectionString)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
            ConnectionString = connectionString;
            return this;
        }

        /// <summary>Adds additional EF Core options configuration.</summary>
        /// <param name="configureOptions">The options configuration callback.</param>
        /// <returns>This configuration.</returns>
        public DatabaseFluentConfiguration ConfigureOptions(
            Action<DbContextOptionsBuilder> configureOptions)
        {
            ArgumentNullException.ThrowIfNull(configureOptions);
            OptionsConfiguration += configureOptions;
            return this;
        }
    }
}
