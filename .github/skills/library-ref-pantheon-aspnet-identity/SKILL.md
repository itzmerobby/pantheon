---
name: library-ref-pantheon-aspnet-identity
description: User's guide on using the Pantheon.AspNet.Identity NuGet package. Use when working with Pantheon.AspNet.Identity.
---

# Pantheon.AspNet.Identity

Integrates ASP.NET Core Identity services with a Pantheon ASP.NET Core application. `IdentityModule<TUser>` registers Identity Core, the sign-in manager, an application cookie scheme, authorization services, and authentication and authorization middleware. It does **not** choose or register a user store. Targets .NET 10 and requires `Microsoft.AspNetCore.App` and `Pantheon.AspNet`.

```shell
dotnet add package Pantheon.AspNet.Identity
```

## Public API

All public types are in namespace `Pantheon.AspNet.Identity`.

```csharp
public sealed class IdentityFluentConfiguration
{
    public Action<IdentityOptions>? IdentityOptionsConfiguration { get; private set; }
    public Action<AuthenticationOptions>? AuthenticationOptionsConfiguration { get; private set; }
    public Action<CookieAuthenticationOptions>? ApplicationCookieConfiguration { get; private set; }
    public Action<AuthorizationOptions>? AuthorizationOptionsConfiguration { get; private set; }

    public IdentityFluentConfiguration ConfigureIdentity(Action<IdentityOptions> configure);
    public IdentityFluentConfiguration ConfigureAuthentication(Action<AuthenticationOptions> configure);
    public IdentityFluentConfiguration ConfigureApplicationCookie(Action<CookieAuthenticationOptions> configure);
    public IdentityFluentConfiguration ConfigureAuthorization(Action<AuthorizationOptions> configure);
}

public sealed class IdentityModule<TUser> :
    IConfigurableModule<
        ModularWebApplication,
        ModularWebApplicationBuilder,
        IdentityFluentConfiguration>
    where TUser : class
{
    public IdentityFluentConfiguration FluentConfiguration { get; } = new();
    public Type[] Dependencies => [];
    public void ConfigureBuilder(ModularWebApplicationBuilder builder);
    public void ConfigureApplication(ModularWebApplication app);
}
```

Option types are from `Microsoft.AspNetCore.Identity`, `Microsoft.AspNetCore.Authentication`, `Microsoft.AspNetCore.Authentication.Cookies`, and `Microsoft.AspNetCore.Authorization`.

Each `Configure*` method throws `ArgumentNullException` on a null `configure`, appends the callback with `+=`, and returns `this`, so the same callback slot can be configured multiple times in registration order.

Defaults applied by `ConfigureBuilder` when no callback overrides them:

- `AddIdentityCore<TUser>(...)` with the standard ASP.NET Core `IdentityOptions` defaults, then `AddSignInManager()`.
- `AddAuthentication(...)` sets `options.DefaultScheme = IdentityConstants.ApplicationScheme` before invoking `AuthenticationOptionsConfiguration`; `.AddCookie(IdentityConstants.ApplicationScheme, ...)` registers the application cookie scheme and invokes `ApplicationCookieConfiguration`.
- `AddAuthorization(...)` invokes `AuthorizationOptionsConfiguration`.

## Usage

```csharp
using Microsoft.AspNetCore.Identity;
using Pantheon;
using Pantheon.AspNet;
using Pantheon.AspNet.Identity;

var builder = ModularWebApplication.CreateBuilder(args);
var application =
    new ModularApplication<ModularWebApplication, ModularWebApplicationBuilder>(builder);

application.AddModule<IdentityModule<AppUser>, IdentityFluentConfiguration>(
    configuration => configuration
        .ConfigureIdentity(options =>
            options.Password.RequireDigit = true)
        .ConfigureAuthentication(options =>
            options.DefaultChallengeScheme = IdentityConstants.ApplicationScheme)
        .ConfigureApplicationCookie(options =>
            options.Cookie.Name = "my-app")
        .ConfigureAuthorization(options =>
            options.AddPolicy("admin", policy =>
                policy.RequireRole("Admin"))));

await application.RunAsync();

sealed class AppUser : IdentityUser;
```

## Behavior and constraints

- **Lifecycle:** `ConfigureBuilder` registers services on `builder.Services`; `ConfigureApplication` calls `app.Application.UseAuthentication()` followed by `app.Application.UseAuthorization()` on the wrapped `WebApplication`. Register application middleware and routes that depend on the authenticated principal **after** this module so they run after authentication/authorization middleware.
- **User store is required:** `AddIdentityCore<TUser>` does not register `IUserStore<TUser>` or a database provider. Register a store separately before running the application (see `Pantheon.Data.Identity`), or resolution of sign-in/user-manager services will fail.
- **Exception handling:** `ConfigureIdentity` / `ConfigureAuthentication` / `ConfigureApplicationCookie` / `ConfigureAuthorization` throw `ArgumentNullException` for a null callback; `ConfigureBuilder` and `ConfigureApplication` throw `ArgumentNullException` for a null builder/app. Exceptions thrown by module callbacks during `ModularApplication.Run`/`RunAsync` are wrapped by `Pantheon` in `PantheonPackageException` with codes `PANTHEONMOD000008` (builder phase) or `PANTHEONMOD000009` (application phase) and the original exception as `InnerException`.
- **App responsibilities:** Password management, sign-in endpoints, and application-specific account flows are not provided by this package.

## Related packages

- `Pantheon.AspNet` — required host types `ModularWebApplication` and `ModularWebApplicationBuilder`.
- `Pantheon.Data.Identity` — provides `IdentityEntityFrameworkModule<TUser, TDbContext>` for EF Core Identity stores; it declares `Dependencies => [typeof(IdentityModule<TUser>)]`, so both modules must be registered and the Identity `DbContext` must already be registered with `builder.Services` (with an EF Core provider such as `Microsoft.EntityFrameworkCore.Sqlite`).
- `Pantheon.AspNet.Identity.MailIntegration` — bridges `Pantheon.Mail.IMailSender` to the generic and non-generic ASP.NET Core Identity email sender interfaces.
