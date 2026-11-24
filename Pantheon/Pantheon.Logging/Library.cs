using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Pantheon;
using Pantheon.AspNet;
using Pantheon.DependencyInjection;

namespace Pantheon.Logging
{
    /// <summary>
    /// Configuration for a Pantheon logging module.
    /// </summary>
    public sealed class LoggingFluentConfiguration
    {
        /// <summary>Gets the minimum logging level.</summary>
        public LogLevel? MinimumLevel { get; private set; }

        /// <summary>Gets additional logging builder configuration.</summary>
        public Action<ILoggingBuilder>? BuilderConfiguration { get; private set; }

        /// <summary>Sets the minimum logging level.</summary>
        /// <param name="minimumLevel">The minimum level to emit.</param>
        /// <returns>This configuration.</returns>
        public LoggingFluentConfiguration SetMinimumLevel(LogLevel minimumLevel)
        {
            MinimumLevel = minimumLevel;
            return this;
        }

        /// <summary>Adds logging builder configuration.</summary>
        /// <param name="configure">The logging builder configuration callback.</param>
        /// <returns>This configuration.</returns>
        public LoggingFluentConfiguration Configure(Action<ILoggingBuilder> configure)
        {
            ArgumentNullException.ThrowIfNull(configure);
            BuilderConfiguration += configure;
            return this;
        }
    }

    /// <summary>
    /// Registers Microsoft logging for Generic Host and ASP.NET Core Pantheon applications.
    /// </summary>
    public sealed class LoggingModule :
        IConfigurableModule<
            DependencyInjectionApplication,
            DependencyInjectionApplicationBuilder,
            LoggingFluentConfiguration>,
        IConfigurableModule<
            ModularWebApplication,
            ModularWebApplicationBuilder,
            LoggingFluentConfiguration>
    {
        /// <inheritdoc />
        public LoggingFluentConfiguration FluentConfiguration { get; } = new();

        /// <inheritdoc />
        public Type[] Dependencies => [];

        /// <inheritdoc />
        public void ConfigureBuilder(DependencyInjectionApplicationBuilder builder)
        {
            ArgumentNullException.ThrowIfNull(builder);
            builder.Services.AddLogging(logging =>
            {
                ConfigureLogging(logging, FluentConfiguration);
            });
        }

        /// <inheritdoc />
        public void ConfigureApplication(DependencyInjectionApplication app)
        {
        }

        /// <inheritdoc />
        public void ConfigureBuilder(ModularWebApplicationBuilder builder)
        {
            ArgumentNullException.ThrowIfNull(builder);
            ConfigureLogging(builder.Logging, FluentConfiguration);
        }

        /// <inheritdoc />
        public void ConfigureApplication(ModularWebApplication app)
        {
        }

        private static void ConfigureLogging(
            ILoggingBuilder logging,
            LoggingFluentConfiguration configuration)
        {
            if (configuration.MinimumLevel is { } minimumLevel)
            {
                logging.SetMinimumLevel(minimumLevel);
            }

            configuration.BuilderConfiguration?.Invoke(logging);
        }
    }
}
