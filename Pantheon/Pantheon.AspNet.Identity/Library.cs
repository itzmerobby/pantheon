using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Pantheon.AspNet;

namespace Pantheon.AspNet.Identity
{
    /// <summary>
    /// Fluent configuration for ASP.NET Core Identity modules.
    /// </summary>
    public sealed class IdentityFluentConfiguration
    {
        /// <summary>Gets the Identity options configuration callback.</summary>
        public Action<IdentityOptions>? IdentityOptionsConfiguration { get; private set; }

        /// <summary>Gets the application cookie configuration callback.</summary>
        public Action<CookieAuthenticationOptions>? ApplicationCookieConfiguration { get; private set; }

        /// <summary>Adds an Identity options configuration callback.</summary>
        /// <param name="configure">The configuration callback.</param>
        /// <returns>This configuration.</returns>
        public IdentityFluentConfiguration ConfigureIdentity(
            Action<IdentityOptions> configure)
        {
            ArgumentNullException.ThrowIfNull(configure);
            IdentityOptionsConfiguration += configure;
            return this;
        }

        /// <summary>Adds an application cookie configuration callback.</summary>
        /// <param name="configure">The configuration callback.</param>
        /// <returns>This configuration.</returns>
        public IdentityFluentConfiguration ConfigureApplicationCookie(
            Action<CookieAuthenticationOptions> configure)
        {
            ArgumentNullException.ThrowIfNull(configure);
            ApplicationCookieConfiguration += configure;
            return this;
        }
    }

    /// <summary>
    /// Configures authentication and authorization middleware for ASP.NET Core applications.
    /// </summary>
    public sealed class IdentityModule :
        IConfigurableModule<
            ModularWebApplication,
            ModularWebApplicationBuilder,
            IdentityFluentConfiguration>
    {
        /// <inheritdoc />
        public IdentityFluentConfiguration FluentConfiguration { get; } = new();

        /// <inheritdoc />
        public Type[] Dependencies => [];

        /// <inheritdoc />
        public void ConfigureBuilder(ModularWebApplicationBuilder builder)
        {
            ArgumentNullException.ThrowIfNull(builder);
        }

        /// <inheritdoc />
        public void ConfigureApplication(ModularWebApplication app)
        {
            ArgumentNullException.ThrowIfNull(app);
            app.Application.UseAuthentication();
            app.Application.UseAuthorization();
        }
    }

    /// <summary>
    /// Registers ASP.NET Core Identity core services and authentication middleware
    /// for a user type.
    /// </summary>
    /// <typeparam name="TUser">The application user type.</typeparam>
    public sealed class IdentityModule<TUser> :
        IConfigurableModule<
            ModularWebApplication,
            ModularWebApplicationBuilder,
            IdentityFluentConfiguration>
        where TUser : class
    {
        /// <inheritdoc />
        public IdentityFluentConfiguration FluentConfiguration { get; } = new();

        /// <inheritdoc />
        public Type[] Dependencies => [];

        /// <inheritdoc />
        public void ConfigureBuilder(ModularWebApplicationBuilder builder)
        {
            ArgumentNullException.ThrowIfNull(builder);

            var identityBuilder = builder.Services.AddIdentityCore<TUser>(
                options =>
                {
                    FluentConfiguration.IdentityOptionsConfiguration?.Invoke(options);
                });
            identityBuilder.AddSignInManager();

            builder.Services
                .AddAuthentication(IdentityConstants.ApplicationScheme)
                .AddCookie(
                    IdentityConstants.ApplicationScheme,
                    options =>
                    {
                        FluentConfiguration.ApplicationCookieConfiguration?.Invoke(options);
                    });
        }

        /// <inheritdoc />
        public void ConfigureApplication(ModularWebApplication app)
        {
            ArgumentNullException.ThrowIfNull(app);
            app.Application.UseAuthentication();
            app.Application.UseAuthorization();
        }
    }
}
