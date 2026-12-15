# Pantheon.AspNet

`Pantheon.AspNet` adapts ASP.NET Core's `WebApplication` and
`WebApplicationBuilder` to Pantheon's application and builder contracts.
Use it to compose a web application from Pantheon modules while retaining the
standard ASP.NET Core services, middleware, routing, and hosting APIs.

```shell
dotnet add package Pantheon.AspNet
```

## Create and run a modular web application

```csharp
using Microsoft.AspNetCore.Builder;
using Pantheon;
using Pantheon.AspNet;

var builder = ModularWebApplication.CreateBuilder(args);
var application =
    new ModularApplication<ModularWebApplication, ModularWebApplicationBuilder>(builder);

application.AddModule(new GreetingModule());
await application.RunAsync();

sealed class GreetingModule :
    IModule<ModularWebApplication, ModularWebApplicationBuilder>
{
    public Type[] Dependencies => [];

    public void ConfigureBuilder(ModularWebApplicationBuilder builder)
    {
    }

    public void ConfigureApplication(ModularWebApplication app)
    {
        app.Application.MapGet("/", () => "Hello from Pantheon");
    }
}
```

Modules register services in `ConfigureBuilder` and configure endpoints or
middleware in `ConfigureApplication`. Pantheon runs all builder callbacks,
builds the web application, then runs all application callbacks. Module
registration order is preserved.

## Builder variants

`ModularWebApplicationBuilder` provides wrappers for ASP.NET Core's standard,
slim, and empty builders:

- `Create(args)` and `Create(WebApplicationOptions)`
- `CreateSlim(args)` and `CreateSlim(WebApplicationOptions)`
- `CreateEmpty(WebApplicationOptions)`

`ModularWebApplication` also provides `CreateBuilder`,
`CreateSlimBuilder`, and `CreateEmptyBuilder` convenience methods. The wrapped
ASP.NET objects are available through `Builder` and `Application` when you
need APIs not surfaced by the wrappers.

The wrappers implement Pantheon's `IApplication` and
`IApplicationBuilder<TApplication>` contracts. ASP.NET-specific modules such
as `Pantheon.AspNet.Blazor` and `Pantheon.AspNet.Identity` use the concrete
`ModularWebApplication` and `ModularWebApplicationBuilder` types.

## Related packages

- [`Pantheon`](../Pantheon/README.md) defines the composition and module
  contracts.
- [`Pantheon.AspNet.Blazor`](../Pantheon.AspNet.Blazor/README.md) adds Razor
  Components endpoints and render modes.
- [`Pantheon.AspNet.Identity`](../Pantheon.AspNet.Identity/README.md) adds
  ASP.NET Core Identity services with configurable authentication and
  authorization.
