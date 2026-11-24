using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Pantheon;
using Pantheon.AspNet;
using Pantheon.DependencyInjection;
using Pantheon.Logging;
using Sentry;
using Sentry.AspNetCore;
using Sentry.Extensions.Logging;
using Microsoft.AspNetCore.Builder;
using Sentry.Extensions.Hosting;
using Microsoft.Extensions.Hosting;

namespace Pantheon.Logging.Sentry
{
    /// <summary>
    /// Configuration for a Pantheon Sentry logging module.
    /// </summary>
    public sealed class SentryLoggingFluentConfiguration
    {
        /// <summary>Gets the Sentry DSN.</summary>
        public string? Dsn { get; private set; }

        /// <summary>Gets additional Sentry logging options configuration.</summary>
        public Action<SentryLoggingOptions>? LoggingOptionsConfiguration { get; private set; }

        /// <summary>Gets additional Sentry ASP.NET Core options configuration.</summary>
        public Action<SentryAspNetCoreOptions>? AspNetCoreOptionsConfiguration { get; private set; }

        /// <summary>Sets the Sentry DSN.</summary>
        /// <param name="dsn">The Sentry DSN.</param>
        /// <returns>This configuration.</returns>
        public SentryLoggingFluentConfiguration UseDsn(string dsn)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(dsn);
            Dsn = dsn;
            return this;
        }

        /// <summary>Adds Sentry logging options configuration.</summary>
        /// <param name="configure">The logging options callback.</param>
        /// <returns>This configuration.</returns>
        public SentryLoggingFluentConfiguration ConfigureLogging(
            Action<SentryLoggingOptions> configure)
        {
            ArgumentNullException.ThrowIfNull(configure);
            LoggingOptionsConfiguration += configure;
            return this;
        }

        /// <summary>Adds Sentry ASP.NET Core options configuration.</summary>
        /// <param name="configure">The ASP.NET Core options callback.</param>
        /// <returns>This configuration.</returns>
        public SentryLoggingFluentConfiguration ConfigureAspNetCore(
            Action<SentryAspNetCoreOptions> configure)
        {
            ArgumentNullException.ThrowIfNull(configure);
            AspNetCoreOptionsConfiguration += configure;
            return this;
        }
    }

    /// <summary>
    /// Registers Sentry logging and request integration for Pantheon applications.
    /// </summary>
    public sealed class SentryLoggingModule :
        IConfigurableModule<
            DependencyInjectionApplication,
            DependencyInjectionApplicationBuilder,
            SentryLoggingFluentConfiguration>,
        IConfigurableModule<
            ModularWebApplication,
            ModularWebApplicationBuilder,
            SentryLoggingFluentConfiguration>
    {
        /// <inheritdoc />
        public SentryLoggingFluentConfiguration FluentConfiguration { get; } = new();

        /// <inheritdoc />
        public Type[] Dependencies => [];

        /// <inheritdoc />
        public void ConfigureBuilder(DependencyInjectionApplicationBuilder builder)
        {
            ArgumentNullException.ThrowIfNull(builder);
            builder.Services.AddLogging(logging =>
            {
                logging.AddSentry(options =>
                {
                    FluentConfiguration.LoggingOptionsConfiguration?.Invoke(options);
                });
            });

            builder.Builder.UseSentry(options =>
            {
                if (FluentConfiguration.Dsn is not null)
                {
                    options.Dsn = FluentConfiguration.Dsn;
                }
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
            builder.Logging.AddSentry(options =>
            {
                FluentConfiguration.LoggingOptionsConfiguration?.Invoke(options);
            });
            builder.Builder.UseSentry(options =>
            {
                if (FluentConfiguration.Dsn is not null)
                {
                    options.Dsn = FluentConfiguration.Dsn;
                }

                FluentConfiguration.AspNetCoreOptionsConfiguration?.Invoke(options);
            });
        }

        /// <inheritdoc />
        public void ConfigureApplication(ModularWebApplication app)
        {
        }

    }
}
