# Pantheon.AspNet.Identity

`Pantheon.AspNet.Identity` integrates ASP.NET Core Identity services and
authentication middleware with a Pantheon ASP.NET Core application.
`IdentityModule<TUser>` registers Identity Core, the sign-in manager, and the
application cookie scheme. It does not choose or register a user store; add
the store implementation your application needs.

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
        .ConfigureApplicationCookie(options =>
            options.Cookie.Name = "my-app"));

await application.RunAsync();

sealed class AppUser : IdentityUser;
```

The module configures `IdentityOptions` through `ConfigureIdentity` and
`CookieAuthenticationOptions` through `ConfigureApplicationCookie`. Each
callback is optional and can be registered more than once.

The generic module adds authentication and authorization middleware to the
built application. Ensure any application-specific middleware and routes that
depend on the authenticated principal are ordered accordingly.

`IdentityModule` without a user type only adds the authentication and
authorization middleware. It does not register Identity services or user
stores. Use `IdentityModule<TUser>` for the usual Identity setup.

## Add a user store

Register a store implementation separately. For EF Core stores, install
[`Pantheon.Data.Identity`](../Pantheon.Data.Identity/README.md), define an
Identity `DbContext`, and register
`IdentityEntityFrameworkModule<TUser, TDbContext>`. The DbContext must already
be registered with the host's service collection.

The package targets .NET 10 and uses ASP.NET Core's Identity and authentication
APIs. Password management, sign-in endpoints, authorization policies, and
application-specific account flows remain the responsibility of your app.
