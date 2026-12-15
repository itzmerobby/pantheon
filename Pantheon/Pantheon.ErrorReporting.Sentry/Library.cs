using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Pantheon.AspNet;
using Pantheon.ErrorReporting;
using Sentry;
using Sentry.AspNetCore;
using Sentry.Extensibility;

namespace Pantheon.ErrorReporting.Sentry
{
    /// <summary>
    /// Configuration for a Pantheon Sentry error-reporting module.
    /// </summary>
    public sealed class SentryErrorReportingFluentConfiguration
    {
        /// <summary>Gets the Sentry DSN.</summary>
        public string? Dsn { get; private set; }

        /// <summary>Gets additional Sentry SDK options configuration.</summary>
        public Action<SentryOptions>? SentryOptionsConfiguration { get; private set; }

        /// <summary>Gets additional ASP.NET Core Sentry options configuration.</summary>
        public Action<SentryAspNetCoreOptions>? AspNetCoreOptionsConfiguration { get; private set; }

        /// <summary>Sets the Sentry DSN.</summary>
        /// <param name="dsn">The Sentry DSN.</param>
        /// <returns>This configuration.</returns>
        public SentryErrorReportingFluentConfiguration UseDsn(string dsn)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(dsn);
            Dsn = dsn;
            return this;
        }

        /// <summary>Adds additional Sentry SDK options configuration.</summary>
        /// <param name="configure">The Sentry options callback.</param>
        /// <returns>This configuration.</returns>
        public SentryErrorReportingFluentConfiguration Configure(
            Action<SentryOptions> configure)
        {
            ArgumentNullException.ThrowIfNull(configure);
            SentryOptionsConfiguration += configure;
            return this;
        }

        /// <summary>Adds additional ASP.NET Core Sentry options configuration.</summary>
        /// <param name="configure">The ASP.NET Core Sentry options callback.</param>
        /// <returns>This configuration.</returns>
        public SentryErrorReportingFluentConfiguration ConfigureAspNetCore(
            Action<SentryAspNetCoreOptions> configure)
        {
            ArgumentNullException.ThrowIfNull(configure);
            AspNetCoreOptionsConfiguration += configure;
            return this;
        }
    }

    /// <summary>
    /// Registers Sentry as the application's <see cref="IErrorReporter"/>.
    /// </summary>
    public sealed class SentryErrorReportingModule :
        IConfigurableModule<
            IApplication,
            IApplicationBuilder<IApplication>,
            SentryErrorReportingFluentConfiguration>,
        IConfigurableModule<
            ModularWebApplication,
            ModularWebApplicationBuilder,
            SentryErrorReportingFluentConfiguration>
    {
        /// <inheritdoc />
        public SentryErrorReportingFluentConfiguration FluentConfiguration { get; } = new();

        /// <inheritdoc />
        public Type[] Dependencies => [];

        /// <inheritdoc />
        public void ConfigureBuilder(IApplicationBuilder<IApplication> builder)
        {
            ArgumentNullException.ThrowIfNull(builder);

            SentrySdk.Init(options =>
            {
                if (FluentConfiguration.Dsn is not null)
                {
                    options.Dsn = FluentConfiguration.Dsn;
                }

                FluentConfiguration.SentryOptionsConfiguration?.Invoke(options);
            });

            builder.Services.AddSingleton<IHub>(HubAdapter.Instance);
            builder.Services.AddSingleton<IErrorReporter, SentryErrorReporter>();
        }

        /// <inheritdoc />
        public void ConfigureApplication(IApplication app)
        {
        }

        /// <inheritdoc />
        public void ConfigureBuilder(ModularWebApplicationBuilder builder)
        {
            ArgumentNullException.ThrowIfNull(builder);

            builder.Builder.UseSentry(options =>
            {
                if (FluentConfiguration.Dsn is not null)
                {
                    options.Dsn = FluentConfiguration.Dsn;
                }

                FluentConfiguration.SentryOptionsConfiguration?.Invoke(options);
                FluentConfiguration.AspNetCoreOptionsConfiguration?.Invoke(options);
            });

            builder.Services.AddSingleton<IErrorReporter, SentryErrorReporter>();
        }

        /// <inheritdoc />
        public void ConfigureApplication(ModularWebApplication app)
        {
        }
    }

    /// <summary>Captures error reports through a Sentry <see cref="IHub"/>.</summary>
    public sealed class SentryErrorReporter : IErrorReporter
    {
        private readonly IHub hub;

        /// <summary>Creates a Sentry error reporter.</summary>
        /// <param name="hub">The Sentry hub used to capture reports.</param>
        public SentryErrorReporter(IHub hub)
        {
            this.hub = hub ?? throw new ArgumentNullException(nameof(hub));
        }

        /// <inheritdoc />
        public Task CaptureExceptionAsync(
            Exception exception,
            ErrorReportContext? context = null,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(exception);
            cancellationToken.ThrowIfCancellationRequested();

            hub.CaptureException(exception, scope => ApplyContext(scope, context));
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public Task CaptureMessageAsync(
            string message,
            ErrorSeverity severity = ErrorSeverity.Error,
            ErrorReportContext? context = null,
            CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(message);
            cancellationToken.ThrowIfCancellationRequested();

            hub.CaptureMessage(
                message,
                scope => ApplyContext(scope, context),
                MapSeverity(severity));
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public async Task FlushAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await hub.FlushAsync(TimeSpan.FromSeconds(2))
                .WaitAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        private static void ApplyContext(Scope scope, ErrorReportContext? context)
        {
            if (context is null)
            {
                return;
            }

            foreach (var tag in context.Tags)
            {
                scope.SetTag(tag.Key, tag.Value);
            }

            foreach (var property in context.Properties)
            {
                scope.SetExtra(property.Key, property.Value);
            }

            if (context.UserId is not null || context.UserName is not null)
            {
                scope.User = new SentryUser
                {
                    Id = context.UserId,
                    Username = context.UserName
                };
            }
        }

        private static SentryLevel MapSeverity(ErrorSeverity severity) =>
            severity switch
            {
                ErrorSeverity.Debug => SentryLevel.Debug,
                ErrorSeverity.Information => SentryLevel.Info,
                ErrorSeverity.Warning => SentryLevel.Warning,
                ErrorSeverity.Error => SentryLevel.Error,
                ErrorSeverity.Fatal => SentryLevel.Fatal,
                _ => SentryLevel.Error
            };
    }
}
