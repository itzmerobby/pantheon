# Pantheon.AspNet.Identity

`Pantheon.AspNet.Identity` integrates ASP.NET Core Identity services with a
Pantheon ASP.NET Core application.
`IdentityModule<TUser>` registers Identity Core, the sign-in manager, an
application cookie scheme, authorization services, and authentication and
authorization middleware. It does not choose or register a user store.

```shell
dotnet add package Pantheon.AspNet.Identity
```

## Register Identity

Define your user type, then register the module with the modular web
application:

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

The module exposes optional callbacks for `IdentityOptions`,
`AuthenticationOptions`, `CookieAuthenticationOptions`, and
`AuthorizationOptions`. Each callback can be registered more than once. The
module configures authentication before authorization middleware; register
application middleware and routes that depend on the authenticated principal
after the module.

## Add a user store

Register a store implementation separately. For EF Core stores, install
[`Pantheon.Data.Identity`](../Pantheon.Data.Identity/README.md), define an
Identity `DbContext`, and register
`IdentityEntityFrameworkModule<TUser, TDbContext>`. The DbContext must already
be registered with the host's service collection.

The package targets .NET 10 and uses ASP.NET Core Identity, authentication, and
authorization APIs. Password management, sign-in endpoints, and
application-specific account flows remain the responsibility of your app.

To send Identity confirmation and password-reset emails through
`Pantheon.Mail.IMailSender`, install
[`Pantheon.AspNet.Identity.MailIntegration`](../Pantheon.AspNet.Identity.MailIntegration/README.md).
