---
name: library-ref-pantheon-aspnet
description: User's guide on using the Pantheon.AspNet NuGet package. Use when working with Pantheon.AspNet.
---

# Pantheon.AspNet

`Pantheon.AspNet` adapts ASP.NET Core's `WebApplication` and `WebApplicationBuilder` to Pantheon's `IApplication` and `IApplicationBuilder<T>` contracts. Use it to compose a web application from Pantheon modules while retaining standard ASP.NET Core services, middleware, routing, and hosting APIs. Install with:

```shell
dotnet add package Pantheon.AspNet
```

Requires .NET 10 (`net10.0`) and the `Microsoft.AspNetCore.App` shared framework. References `Pantheon` and `Pantheon.Common` (installed transitively).

## Public API

Two sealed forwarding wrappers in namespace `Pantheon.AspNet`.

### `ModularWebApplication`

```csharp
public sealed class ModularWebApplication :
    IApplication,                                      // Pantheon
    Microsoft.AspNetCore.Builder.IApplicationBuilder,
    IEndpointRouteBuilder,
    IDisposable,
    IAsyncDisposable
{
    public ModularWebApplication(WebApplication application);

    public WebApplication Application { get; }
    public IServiceProvider Services => Application.Services;
    public IConfiguration Configuration => Application.Configuration;
    public IHostEnvironment Environment => Application.Environment;
    public IHostApplicationLifetime Lifetime => Application.Lifetime;
    public ILogger Logger => Application.Logger;
    public ICollection<string> Urls => Application.Urls;

    public Microsoft.AspNetCore.Builder.IApplicationBuilder Use(
        Func<RequestDelegate, RequestDelegate> middleware);
    public Microsoft.AspNetCore.Builder.IApplicationBuilder New();

    public void Run();
    public void Run(string? url);
    public Task RunAsync(CancellationToken cancellationToken = default);
    public Task RunAsync(string? url);
    public Task StartAsync(CancellationToken cancellationToken = default);
    public Task StopAsync(CancellationToken cancellationToken = default);
    public void Dispose();
    public ValueTask DisposeAsync();
}
```

Also provides explicit implementations of `IApplicationBuilder.ApplicationServices` (get/set), `IApplicationBuilder.ServerFeatures`, `IApplicationBuilder.Properties`, `IApplicationBuilder.Build()`, `IEndpointRouteBuilder.DataSources`, `IEndpointRouteBuilder.ServiceProvider`, and `IEndpointRouteBuilder.CreateApplicationBuilder()`, all forwarding to the wrapped `WebApplication`.

Static factories:

```csharp
public static ModularWebApplication Create(string[]? args = null);
public static ModularWebApplicationBuilder CreateBuilder(string[]? args = null);
public static ModularWebApplicationBuilder CreateBuilder(WebApplicationOptions options);
public static ModularWebApplicationBuilder CreateSlimBuilder(string[]? args = null);
public static ModularWebApplicationBuilder CreateSlimBuilder(WebApplicationOptions options);
public static ModularWebApplicationBuilder CreateEmptyBuilder(WebApplicationOptions options);
```

### `ModularWebApplicationBuilder`

```csharp
public sealed class ModularWebApplicationBuilder :
    IApplicationBuilder<IApplication>,
    IApplicationBuilder<ModularWebApplication>,
    IHostApplicationBuilder
{
    public ModularWebApplicationBuilder(WebApplicationBuilder builder);

    public WebApplicationBuilder Builder { get; }
    public IHostEnvironment Environment => Builder.Environment;
    public ConfigurationManager Configuration => Builder.Configuration;
    public IServiceCollection Services => Builder.Services;
    public ILoggingBuilder Logging => Builder.Logging;
    public IMetricsBuilder Metrics => Builder.Metrics;
    public ConfigureHostBuilder Host => Builder.Host;
    public ConfigureWebHostBuilder WebHost => Builder.WebHost;

    public void ConfigureContainer<TContainerBuilder>(
        IServiceProviderFactory<TContainerBuilder> factory,
        Action<TContainerBuilder>? configure = null)
        where TContainerBuilder : notnull;

    public ModularWebApplication Build();
}
```

`IApplicationBuilder<ModularWebApplication>.Build()` and `IApplicationBuilder<IApplication>.Build()` are explicit implementations that also return `ModularWebApplication` (from `Builder.Build()`); `IHostApplicationBuilder.Configuration` and `Properties` are explicitly forwarded.

Static factories:

```csharp
public static ModularWebApplicationBuilder Create(string[]? args = null);
public static ModularWebApplicationBuilder Create(WebApplicationOptions options);
public static ModularWebApplicationBuilder CreateSlim(string[]? args = null);
public static ModularWebApplicationBuilder CreateSlim(WebApplicationOptions options);
public static ModularWebApplicationBuilder CreateEmpty(WebApplicationOptions options);
```

Error codes (`Pantheon.Common.PantheonPackageException.Code`):

| Code | Condition |
| --- | --- |
| `PANTHEONMOD000015` | `ModularWebApplication` constructor received a `null` `WebApplication` |
| `PANTHEONMOD000016` | `ModularWebApplicationBuilder` constructor received a `null` `WebApplicationBuilder` |

## Usage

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

Modules register services in `ConfigureBuilder` (via `builder.Services`, `builder.Configuration`, `builder.Logging`, `builder.Host`, `builder.WebHost`, or `builder.Builder`) and configure endpoints or middleware in `ConfigureApplication` (via `app.Application`, or directly through `app`'s `IApplicationBuilder`/`IEndpointRouteBuilder` surface such as `app.Use(...)`).

## Behavior and constraints

- Pantheon runs all `ConfigureBuilder` callbacks, calls `ModularWebApplicationBuilder.Build()` (wrapping the resulting `WebApplication` in `ModularWebApplication`), then runs all `ConfigureApplication` callbacks, then runs the application. Module registration order is preserved; dependencies must be registered explicitly and no modules are reordered or auto-added by `ModularApplication`. A `ModularApplication` instance can be run only once.
- `ModularWebApplication.RunAsync(CancellationToken)` forwards to `((IHost)Application).RunAsync(cancellationToken)`; `Run()`, `Run(string?)`, `RunAsync(string?)`, `StartAsync`, `StopAsync`, `Dispose`, and `DisposeAsync` forward to the wrapped `WebApplication`.
- `ModularWebApplication` implements `IEndpointRouteBuilder` and `Microsoft.AspNetCore.Builder.IApplicationBuilder`, so ASP.NET Core extension methods work on it; `Application` and `Builder` expose the underlying `WebApplication`/`WebApplicationBuilder` for APIs not surfaced by the wrappers.
- `CreateEmpty`/`CreateEmptyBuilder` has no `string[]?` overload — it takes `WebApplicationOptions` only. `ModularWebApplication.Create(string[]?)` has only the `args` overload; `ModularWebApplicationBuilder.Create`, `CreateSlim`, `ModularWebApplication.CreateBuilder`, and `CreateSlimBuilder` accept either `string[]? args = null` (defaulting to `[]`) or `WebApplicationOptions`.
- `ModularWebApplication.Create(string[]?)` builds a `WebApplication` directly without a Pantheon module pipeline; use `ModularWebApplication.CreateBuilder(...)` with `ModularApplication` for modular startup.
- ASP.NET-specific modules such as `Pantheon.AspNet.Blazor` and `Pantheon.AspNet.Identity` target the concrete `ModularWebApplication` and `ModularWebApplicationBuilder` types, so use those exact types in your `IModule<,>` declaration.

## Related packages

- `Pantheon` — defines `IModule<,>`, `ModularApplication<,>`, and the composition lifecycle.
- `Pantheon.Common` — defines `PantheonPackageException` and its `Code` property (transitive dependency).
- `Pantheon.AspNet.Blazor` — Razor Components endpoints and render modes.
- `Pantheon.AspNet.Identity` — ASP.NET Core Identity services with configurable authentication and authorization.
