using System.Reflection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Server;
using Microsoft.Extensions.DependencyInjection;
using Pantheon;
using Pantheon.AspNet;

namespace Pantheon.AspNet.Blazor
{
    /// <summary>
    /// Fluent configuration for a Blazor module.
    /// </summary>
    public sealed class BlazorFluentConfiguration
    {
        private readonly List<Assembly> additionalAssemblies = [];

        internal bool HasInteractiveServer { get; private set; }

        internal bool HasInteractiveWebAssembly { get; private set; }

        internal IReadOnlyList<Assembly> AdditionalAssemblies => additionalAssemblies;

        /// <summary>Enables the Interactive Server render mode.</summary>
        /// <returns>This configuration.</returns>
        public BlazorFluentConfiguration EnableInteractiveServer()
        {
            HasInteractiveServer = true;
            return this;
        }

        /// <summary>Enables the Interactive WebAssembly render mode.</summary>
        /// <returns>This configuration.</returns>
        public BlazorFluentConfiguration EnableInteractiveWebAssembly()
        {
            HasInteractiveWebAssembly = true;
            return this;
        }

        /// <summary>
        /// Enables the Interactive Auto render mode, which requires both Interactive
        /// Server and Interactive WebAssembly support.
        /// </summary>
        /// <returns>This configuration.</returns>
        public BlazorFluentConfiguration EnableInteractiveAuto()
        {
            return EnableInteractiveServer().EnableInteractiveWebAssembly();
        }

        /// <summary>
        /// Adds assemblies whose routable components should be included in endpoint discovery.
        /// </summary>
        /// <param name="assemblies">Assemblies that contain routable components.</param>
        /// <returns>This configuration.</returns>
        public BlazorFluentConfiguration AddAdditionalAssemblies(params Assembly[] assemblies)
        {
            ArgumentNullException.ThrowIfNull(assemblies);

            if (assemblies.Any(assembly => assembly is null))
            {
                throw new ArgumentException(
                    "Additional component assemblies cannot contain null values.",
                    nameof(assemblies));
            }

            additionalAssemblies.AddRange(assemblies);
            return this;
        }
    }

    /// <summary>
    /// Configures Razor Components services and endpoints for a modular ASP.NET Core application.
    /// </summary>
    /// <typeparam name="TApp">The root Razor component for the application.</typeparam>
    public sealed class BlazorModule<TApp> :
        IConfigurableModule<
            ModularWebApplication,
            ModularWebApplicationBuilder,
            BlazorFluentConfiguration>
        where TApp : IComponent
    {
        /// <summary>Gets the module configuration.</summary>
        public BlazorFluentConfiguration FluentConfiguration { get; } = new();

        /// <inheritdoc />
        public Type[] Dependencies => [];

        /// <inheritdoc />
        public void ConfigureBuilder(ModularWebApplicationBuilder builder)
        {
            ArgumentNullException.ThrowIfNull(builder);

            var razorComponents = builder.Services.AddRazorComponents();

            if (FluentConfiguration.HasInteractiveServer)
            {
                razorComponents.AddInteractiveServerComponents();
            }

            if (FluentConfiguration.HasInteractiveWebAssembly)
            {
                razorComponents.AddInteractiveWebAssemblyComponents();
            }
        }

        /// <inheritdoc />
        public void ConfigureApplication(ModularWebApplication app)
        {
            ArgumentNullException.ThrowIfNull(app);

            app.Application.UseAntiforgery();
            var razorComponents = app.Application.MapRazorComponents<TApp>();

            if (FluentConfiguration.AdditionalAssemblies.Count > 0)
            {
                razorComponents.AddAdditionalAssemblies(
                    FluentConfiguration.AdditionalAssemblies.ToArray());
            }

            if (FluentConfiguration.HasInteractiveServer)
            {
                razorComponents.AddInteractiveServerRenderMode();
            }

            if (FluentConfiguration.HasInteractiveWebAssembly)
            {
                razorComponents.AddInteractiveWebAssemblyRenderMode();
            }
        }
    }
}
