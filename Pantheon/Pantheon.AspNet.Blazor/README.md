# Pantheon.AspNet.Blazor

Blazor integration for modular ASP.NET Core applications using
`Pantheon.AspNet`.

```shell
dotnet add package Pantheon.AspNet.Blazor
```

Register a root Razor component and configure the rendering modes the app uses:

```csharp
using Pantheon.AspNet.Blazor;
using Pantheon;
using Pantheon.AspNet;

var builder = ModularWebApplication.CreateBuilder(args);
var application =
    new ModularApplication<ModularWebApplication, ModularWebApplicationBuilder>(builder);

application.AddModule<BlazorModule<App>, BlazorFluentConfiguration>(
    configuration => configuration
        .EnableInteractiveAuto()
        .AddAdditionalAssemblies(typeof(FeaturePage).Assembly));

await application.RunAsync();
```

Static server-side rendering is available by default. Call
`EnableInteractiveServer()`, `EnableInteractiveWebAssembly()`, or
`EnableInteractiveAuto()` to register the corresponding services and endpoints.
Interactive Auto enables both Server and WebAssembly support. The root component
and its descendants still select their render mode with Blazor's `@rendermode`
directive. WebAssembly and Auto also require the application's client-side
components and static web assets to be configured and published as usual.
