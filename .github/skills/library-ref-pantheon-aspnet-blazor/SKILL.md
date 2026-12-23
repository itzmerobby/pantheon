---
name: library-ref-pantheon-aspnet-blazor
description: User's guide on using the Pantheon.AspNet.Blazor NuGet package. Use when working with Pantheon.AspNet.Blazor.
---

# Pantheon.AspNet.Blazor

Configures Razor Components services and endpoints for an ASP.NET Core application composed with Pantheon. Static server-side rendering is enabled by default; interactive hosting modes are opt-in. Targets .NET 10 and depends on `Pantheon.AspNet`, `Microsoft.AspNetCore.App`, and `Microsoft.AspNetCore.Components.WebAssembly.Server` (10.0.15).

```shell
dotnet add package Pantheon.AspNet.Blazor
```

## Public API

All public types are in namespace `Pantheon.AspNet.Blazor`.

```csharp
public sealed class BlazorFluentConfiguration
{
    public BlazorFluentConfiguration EnableInteractiveServer();
    public BlazorFluentConfiguration EnableInteractiveWebAssembly();
    public BlazorFluentConfiguration EnableInteractiveAuto();
    public BlazorFluentConfiguration AddAdditionalAssemblies(params Assembly[] assemblies);
}

public sealed class BlazorModule<TApp> :
    IConfigurableModule<
        ModularWebApplication,
        ModularWebApplicationBuilder,
        BlazorFluentConfiguration>
    where TApp : IComponent
{
    public BlazorFluentConfiguration FluentConfiguration { get; } = new();
    public Type[] Dependencies => [];
    public void ConfigureBuilder(ModularWebApplicationBuilder builder);
    public void ConfigureApplication(ModularWebApplication app);
}
```

`IComponent` is `Microsoft.AspNetCore.Components.IComponent`. Every `BlazorFluentConfiguration` method returns `this`. `EnableInteractiveAuto()` simply calls `EnableInteractiveServer().EnableInteractiveWebAssembly()`, enabling both modes. The flags `HasInteractiveServer`, `HasInteractiveWebAssembly`, and `AdditionalAssemblies` are `internal`, not public members.

## Usage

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

`App` must implement `IComponent` and is typically the app's root Razor component. Add assemblies containing additional routable components with `AddAdditionalAssemblies`.

Enable only the modes the app uses:

- `EnableInteractiveServer()` — Interactive Server services and render mode.
- `EnableInteractiveWebAssembly()` — Interactive WebAssembly services and render mode.
- `EnableInteractiveAuto()` — both Server and WebAssembly support.

Components choose their render mode with Blazor's `@rendermode` directive; with no interactive mode enabled, components render statically on the server.

## Behavior and constraints

- **`ConfigureBuilder`** calls `builder.Services.AddRazorComponents()`, then `AddInteractiveServerComponents()` if `HasInteractiveServer` and `AddInteractiveWebAssemblyComponents()` if `HasInteractiveWebAssembly`.
- **`ConfigureApplication`** calls `app.Application.UseAntiforgery()`, maps `app.Application.MapRazorComponents<TApp>()`, then applies (when non-empty) `AddAdditionalAssemblies(...)`, `AddInteractiveServerRenderMode()`, and `AddInteractiveWebAssemblyRenderMode()` to the endpoint builder. The module adds antiforgery middleware itself, so callers do not need to add it again.
- **Host requirement:** Register `BlazorModule<TApp>` in the same `ModularApplication<ModularWebApplication, ModularWebApplicationBuilder>` as other ASP.NET-specific modules; its callbacks accept `ModularWebApplicationBuilder` and `ModularWebApplication` specifically.
- **Validation:** `AddAdditionalAssemblies` throws `ArgumentNullException` when the array is null and `ArgumentException` (parameter `assemblies`) when any element is null; `ConfigureBuilder` and `ConfigureApplication` throw `ArgumentNullException` for null builder/app. Exceptions from module callbacks during `ModularApplication.Run`/`RunAsync` are wrapped in `PantheonPackageException` with codes `PANTHEONMOD000008` (builder phase) or `PANTHEONMOD000009` (application phase).
- **WebAssembly/Auto hosting:** The module registers services and endpoints only; interactive WebAssembly and Auto still require the normal Blazor client project, static web asset configuration, and publish setup. This package does not create or publish the client project.

## Related packages

- `Pantheon.AspNet` — required host types `ModularWebApplication` and `ModularWebApplicationBuilder`.
