# Pantheon.AspNet.Blazor

`Pantheon.AspNet.Blazor` configures Razor Components services and endpoints
for an ASP.NET Core application composed with Pantheon. Static server-side
rendering is enabled by default; interactive hosting modes are opt-in.

```shell
dotnet add package Pantheon.AspNet.Blazor
```

## Register the root component

Pass the root Razor component type to `BlazorModule<TApp>`:

```csharp
using Pantheon;
using Pantheon.AspNet;
using Pantheon.AspNet.Blazor;

var builder = ModularWebApplication.CreateBuilder(args);
var application =
    new ModularApplication<ModularWebApplication, ModularWebApplicationBuilder>(builder);

application.AddModule<BlazorModule<App>, BlazorFluentConfiguration>(
    configuration => configuration
        .EnableInteractiveServer()
        .AddAdditionalAssemblies(typeof(FeaturePage).Assembly));

await application.RunAsync();
```

`App` must implement `IComponent` and is typically the app's root Razor
component. Add assemblies containing additional routable components with
`AddAdditionalAssemblies`.

## Interactive rendering modes

Enable the modes used by components in the app:

- `EnableInteractiveServer()` registers Interactive Server services and
  endpoints.
- `EnableInteractiveWebAssembly()` registers Interactive WebAssembly services
  and endpoints.
- `EnableInteractiveAuto()` enables both Server and WebAssembly support.

The module registers the services and endpoints; components select their
render mode using Blazor's `@rendermode` directive. If no interactive mode is
enabled, components render statically on the server.

Interactive WebAssembly and Auto also require the normal Blazor client
project, static web asset configuration, and publish setup. This module does
not create or publish the client project for you.

## Middleware and endpoints

The module adds antiforgery middleware and maps Razor Components endpoints
after the ASP.NET Core application is built. Register it in the same
`ModularApplication<ModularWebApplication, ModularWebApplicationBuilder>` as
other ASP.NET-specific modules.

The package targets .NET 10 and requires `Pantheon.AspNet`.
