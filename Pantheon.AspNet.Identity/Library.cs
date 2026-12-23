using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace Pantheon.AspNet.Identity
{
    /// <summary>
    /// Fluent configuration for ASP.NET Core Identity modules.
    /// </summary>
    public sealed class IdentityFluentConfiguration
    {
        /// <summary>Gets the Identity options configuration callback.</summary>
        public Action<IdentityOptions>? IdentityOptionsConfiguration { get; private set; }

        /// <summary>Gets the authentication options configuration callback.</summary>
        public Action<AuthenticationOptions>? AuthenticationOptionsConfiguration { get; private set; }

        /// <summary>Gets the application cookie configuration callback.</summary>
        public Action<CookieAuthenticationOptions>? ApplicationCookieConfiguration { get; private set; }

        /// <summary>Gets the authorization options configuration callback.</summary>
        public Action<AuthorizationOptions>? AuthorizationOptionsConfiguration { get; private set; }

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

        /// <summary>Adds an authentication options configuration callback.</summary>
        /// <param name="configure">The configuration callback.</param>
        /// <returns>This configuration.</returns>
        public IdentityFluentConfiguration ConfigureAuthentication(
            Action<AuthenticationOptions> configure)
        {
            ArgumentNullException.ThrowIfNull(configure);
            AuthenticationOptionsConfiguration += configure;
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

        /// <summary>Adds an authorization options configuration callback.</summary>
        /// <param name="configure">The configuration callback.</param>
        /// <returns>This configuration.</returns>
        public IdentityFluentConfiguration ConfigureAuthorization(
            Action<AuthorizationOptions> configure)
        {
            ArgumentNullException.ThrowIfNull(configure);
            AuthorizationOptionsConfiguration += configure;
            return this;
        }
    }

    /// <summary>
    /// Registers ASP.NET Core Identity, application-cookie authentication, and
    /// authorization services for a user type.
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
            identityBuilder.AddDefaultTokenProviders();

            builder.Services
                .AddAuthentication(
                    options =>
                    {
                        options.DefaultScheme = IdentityConstants.ApplicationScheme;
                        FluentConfiguration.AuthenticationOptionsConfiguration?.Invoke(options);
                    })
                .AddCookie(
                    IdentityConstants.ApplicationScheme,
                    options =>
                    {
                        FluentConfiguration.ApplicationCookieConfiguration?.Invoke(options);
                    });

            builder.Services.AddAuthorization(
                options =>
                {
                    FluentConfiguration.AuthorizationOptionsConfiguration?.Invoke(options);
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
