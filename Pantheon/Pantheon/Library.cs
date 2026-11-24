using Pantheon.Common;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Pantheon
{
    /// <summary>
    /// Pantheon's runnable application abstraction. Implement this on the host
    /// type your application builder produces.
    /// </summary>
    public interface IApplication : IHost
    {
        /// <summary>Runs the application and blocks until it stops.</summary>
        public void Run();

        /// <summary>Runs the application asynchronously until it stops or is cancelled.</summary>
        /// <param name="cancellationToken">A token used to request shutdown.</param>
        /// <returns>A task that completes when the application stops.</returns>
        public Task RunAsync(CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// Builds an application once all configuration is in place.
    /// </summary>
    /// <typeparam name="T">The application type this builder produces.</typeparam>
    public interface IApplicationBuilder<T> where T : class, IApplication
    {
        /// <summary>Creates the application from the current builder state.</summary>
        /// <returns>The built application.</returns>
        public T Build();
    }

    /// <summary>
    /// A self-contained unit of functionality.
    /// </summary>
    /// <typeparam name="TApplication">The application type being composed.</typeparam>
    /// <typeparam name="TBuilder">The builder type that produces the application.</typeparam>
    public interface IModule<TApplication, TBuilder>
      where TApplication : class, IApplication
      where TBuilder : IApplicationBuilder<TApplication>
    {
        /// <summary>
        /// Gets the module types this module depends on.
        /// </summary>
        /// <remarks>
        /// Every type listed here must be registered in the same
        /// <see cref="ModularApplication{TApplication, TBuilder}"/>. If a dependency is
        /// missing, startup fails with a <see cref="PantheonPackageException"/>.
        /// Dependencies are never added automatically; this is deliberate, so that
        /// misconfiguration is reported instead of silently corrected.
        /// Return an empty array if the module has no dependencies.
        /// </remarks>
        public Type[] Dependencies { get; }

        /// <summary>
        /// Called before the application is built. Used to register services,
        /// options, and anything else that must exist before <c>Build()</c>.
        /// </summary>
        /// <param name="builder">The builder that will produce the application.</param>
        public void ConfigureBuilder(TBuilder builder);

        /// <summary>
        /// Called after the application is built and before it runs. Use it for
        /// middleware, endpoints, and other post-build setup.
        /// </summary>
        /// <param name="app">The built application.</param>
        public void ConfigureApplication(TApplication app);
    }

    /// <summary>
    /// A module that exposes a typed fluent configuration object.
    /// </summary>
    /// <typeparam name="TApplication">The application type being composed.</typeparam>
    /// <typeparam name="TBuilder">The builder type that produces the application.</typeparam>
    /// <typeparam name="TFluentConfiguration">The module's configuration type.</typeparam>
    public interface IConfigurableModule<TApplication, TBuilder, TFluentConfiguration> :
        IModule<TApplication, TBuilder>
      where TApplication : class, IApplication
      where TBuilder : IApplicationBuilder<TApplication>
    {
        /// <summary>Gets the configuration object consumed by this module.</summary>
        TFluentConfiguration FluentConfiguration { get; }
    }

    /// <summary>
    /// Applies convention-based configuration to a configurable module.
    /// </summary>
    /// <typeparam name="TFluentConfiguration">The module's configuration type.</typeparam>
    public interface IModuleConfiguration<TFluentConfiguration>
    {
        /// <summary>Configures a module's fluent configuration object.</summary>
        /// <param name="fluentConfiguration">The object to configure.</param>
        public void Configure(TFluentConfiguration fluentConfiguration);
    }

    /// <summary>
    /// Composes a builder and a set of modules into a single runnable application.
    /// </summary>
    /// <remarks>
    /// <para>
    /// When the application is run, startup proceeds in this order: validation,
    /// each module's <see cref="IModule{TApplication, TBuilder}.ConfigureBuilder"/>,
    /// <see cref="IApplicationBuilder{T}.Build"/>, and then each module's
    /// <see cref="IModule{TApplication, TBuilder}.ConfigureApplication"/>.
    /// Modules are invoked in the order they were registered, in both phases.
    /// </para>
    /// <para>
    /// An instance can be run only once. Calling <see cref="Run"/> or
    /// <see cref="RunAsync"/> a second time throws a <see cref="PantheonPackageException"/>.
    /// </para>
    /// </remarks>
    /// <typeparam name="TApplication">The application type being composed.</typeparam>
    /// <typeparam name="TBuilder">The builder type that produces the application.</typeparam>
    public sealed class ModularApplication<TApplication, TBuilder>
      where TApplication : class, IApplication
      where TBuilder : IApplicationBuilder<TApplication>
    {
        private readonly TBuilder builder;
        private TApplication? application;
        private readonly List<IModule<TApplication, TBuilder>> modules;

        /// <summary>
        /// Creates a modular application using the specified builder.
        /// </summary>
        /// <param name="builder">The builder the registered modules will configure.</param>
        public ModularApplication(TBuilder builder)
        {
            if (builder is null)
            {
                throw new PantheonPackageException(
                    "The application builder cannot be null. Supply a builder that can construct the application.",
                    "PANTHEONMOD000013");
            }
            this.builder = builder;
            application = null;
            modules = [];
        }

        private void EnsureApplicationOnlyRunsOnce()
        {
            if (application is not null)
            {
                throw new PantheonPackageException(
                    "This modular application has already been run. Create a new instance before running it again.",
                    "PANTHEONMOD000001");
            }
        }

        private void EnsureApplicationHasModules()
        {
            if (modules.Count == 0)
            {
                throw new PantheonPackageException(
                    "The application has no modules. Register at least one module before running it.",
                    "PANTHEONMOD000002");
            }
        }

        private void ValidateDependencies()
        {
            var moduleTypes = modules.Select(m => m.GetType()).ToHashSet();

            foreach (var module in modules)
            {
                Type[] dependencies;
                try
                {
                    dependencies = module.Dependencies;
                }
                catch (Exception exception)
                {
                    throw new PantheonPackageException(
                        $"Module '{module.GetType().FullName}' threw while reporting its dependencies.",
                        "PANTHEONMOD000005",
                        exception);
                }

                if (dependencies is null)
                {
                    throw new PantheonPackageException(
                        $"Module '{module.GetType().FullName}' returned a null dependency list.",
                        "PANTHEONMOD000006");
                }

                foreach (var dependency in dependencies)
                {
                    if (dependency is null)
                    {
                        throw new PantheonPackageException(
                            $"Module '{module.GetType().FullName}' declared a null dependency. Remove the null entry or specify a module type.",
                            "PANTHEONMOD000007");
                    }

                    if (!moduleTypes.Contains(dependency))
                    {
                        throw new PantheonPackageException(
                            $"Module '{module.GetType().FullName}' depends on '{dependency.FullName}', but that module is not registered. Register the dependency before running the application.",
                            "PANTHEONMOD000003");
                    }
                }
            }
        }

        private void RunPreRunChecks()
        {
            EnsureApplicationOnlyRunsOnce();
            EnsureApplicationHasModules();
            ValidateDependencies();
        }

        private void RunModulesConfigureBuilder()
        {
            foreach (var module in modules)
            {
                try
                {
                    module.ConfigureBuilder(builder);
                }
                catch (Exception exception)
                {
                    throw new PantheonPackageException(
                        $"Module '{module.GetType().FullName}' threw while configuring the application builder.",
                        "PANTHEONMOD000008",
                        exception);
                }
            }
        }

        private void RunModulesConfigureApplication()
        {
            if (application is null)
            {
                throw new PantheonPackageException(
                    "Cannot configure modules because the application has not been built.",
                    "PANTHEONMOD000004");
            }

            foreach (var module in modules)
            {
                try
                {
                    module.ConfigureApplication(application);
                }
                catch (Exception exception)
                {
                    throw new PantheonPackageException(
                        $"Module '{module.GetType().FullName}' threw while configuring the built application.",
                        "PANTHEONMOD000009",
                        exception);
                }
            }
        }

        private void RunBuildPipeline()
        {
            RunModulesConfigureBuilder();
            try
            {
                application = builder.Build();
            }
            catch (Exception exception)
            {
                throw new PantheonPackageException(
                    $"Application builder '{builder.GetType().FullName}' threw while building the application.",
                    "PANTHEONMOD000010",
                    exception);
            }
            RunModulesConfigureApplication();
        }

        /// <summary>
        /// Registers a module with this application.
        /// </summary>
        /// <param name="module">The module to register.</param>
        /// <returns>This application.</returns>
        public ModularApplication<TApplication, TBuilder> AddModule(IModule<TApplication, TBuilder> module)
        {
            if (module is null)
            {
                throw new PantheonPackageException(
                    "The module cannot be null. Supply an implementation of IModule.",
                    "PANTHEONMOD000014");
            }
            modules.Add(module);
            return this;
        }

        /// <summary>
        /// Creates and registers a configurable module after applying the supplied configuration.
        /// </summary>
        /// <typeparam name="TModule">The configurable module type.</typeparam>
        /// <typeparam name="TFluentConfiguration">The module's configuration type.</typeparam>
        /// <param name="configure">Configures the module's fluent configuration object.</param>
        /// <returns>This application.</returns>
        public ModularApplication<TApplication, TBuilder> AddModule<TModule, TFluentConfiguration>(
            Action<TFluentConfiguration> configure)
            where TModule : class, IConfigurableModule<TApplication, TBuilder, TFluentConfiguration>, new()
        {
            return AddModule<TModule, TFluentConfiguration>(() => new TModule(), configure);
        }

        /// <summary>
        /// Creates and registers a configurable module using the supplied factory and configuration.
        /// </summary>
        /// <typeparam name="TModule">The configurable module type.</typeparam>
        /// <typeparam name="TFluentConfiguration">The module's configuration type.</typeparam>
        /// <param name="moduleFactory">Creates the module instance.</param>
        /// <param name="configure">Configures the module's fluent configuration object.</param>
        /// <returns>This application.</returns>
        public ModularApplication<TApplication, TBuilder> AddModule<TModule, TFluentConfiguration>(
            Func<TModule> moduleFactory,
            Action<TFluentConfiguration> configure)
            where TModule : class, IConfigurableModule<TApplication, TBuilder, TFluentConfiguration>
        {
            if (moduleFactory is null)
            {
                throw new PantheonPackageException(
                    "The module factory cannot be null. Supply a factory that creates the configurable module.",
                    "PANTHEONMOD000019");
            }

            if (configure is null)
            {
                throw new PantheonPackageException(
                    "The module configuration callback cannot be null. Supply a callback that configures the module.",
                    "PANTHEONMOD000020");
            }

            TModule module;
            try
            {
                module = moduleFactory();
            }
            catch (Exception exception)
            {
                throw new PantheonPackageException(
                    $"The factory for module '{typeof(TModule).FullName}' threw while creating the module.",
                    "PANTHEONMOD000021",
                    exception);
            }

            if (module is null)
            {
                throw new PantheonPackageException(
                    $"The factory for module '{typeof(TModule).FullName}' returned null.",
                    "PANTHEONMOD000022");
            }

            TFluentConfiguration fluentConfiguration;
            try
            {
                fluentConfiguration = module.FluentConfiguration;
            }
            catch (Exception exception)
            {
                throw new PantheonPackageException(
                    $"Module '{typeof(TModule).FullName}' threw while providing its fluent configuration.",
                    "PANTHEONMOD000023",
                    exception);
            }

            if (fluentConfiguration is null)
            {
                throw new PantheonPackageException(
                    $"Module '{typeof(TModule).FullName}' returned a null fluent configuration.",
                    "PANTHEONMOD000024");
            }

            try
            {
                configure(fluentConfiguration);
            }
            catch (Exception exception)
            {
                throw new PantheonPackageException(
                    $"The configuration callback for module '{typeof(TModule).FullName}' threw.",
                    "PANTHEONMOD000025",
                    exception);
            }

            return AddModule(module);
        }

        /// <summary>
        /// Validates the configuration, builds the application, and runs it,
        /// blocking until it stops.
        /// </summary>
        /// <exception cref="PantheonPackageException">
        /// The application has already been run, has no modules, or a module's
        /// dependency is not registered.
        /// </exception>
        public void Run()
        {
            RunPreRunChecks();
            RunBuildPipeline();
            try
            {
                application!.Run();
            }
            catch (Exception exception)
            {
                throw new PantheonPackageException(
                    $"Application '{typeof(TApplication).FullName}' threw while running.",
                    "PANTHEONMOD000011",
                    exception);
            }
        }

        /// <summary>
        /// Validates the configuration, builds the application, and runs it
        /// asynchronously.
        /// </summary>
        /// <param name="cancellationToken">A token used to request shutdown.</param>
        /// <returns>A task that completes when the application stops.</returns>
        /// <exception cref="PantheonPackageException">
        /// The application has already been run, has no modules, or a module's
        /// dependency is not registered.
        /// </exception>
        public async Task RunAsync(CancellationToken cancellationToken = default)
        {
            RunPreRunChecks();
            RunBuildPipeline();
            try
            {
                await application!.RunAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception)
            {
                throw new PantheonPackageException(
                    $"Application '{typeof(TApplication).FullName}' threw while running asynchronously.",
                    "PANTHEONMOD000012",
                    exception);
            }
        }
    }
}

namespace Pantheon.DependencyInjection
{
    /// <summary>
    /// A Pantheon application backed by the .NET Generic Host.
    /// </summary>
    public sealed class DependencyInjectionApplication :
        IApplication,
        IHost,
        IDisposable
    {
        /// <summary>Wraps a built Generic Host.</summary>
        /// <param name="host">The host to wrap.</param>
        public DependencyInjectionApplication(IHost host)
        {
            if (host is null)
            {
                throw new PantheonPackageException(
                    "The generic host cannot be null. Supply a built IHost instance.",
                    "PANTHEONMOD000017");
            }

            Host = host;
        }

        /// <summary>The wrapped Generic Host.</summary>
        public IHost Host { get; }

        /// <inheritdoc />
        public IServiceProvider Services => Host.Services;

        /// <inheritdoc />
        public void Run() => Host.Run();

        /// <inheritdoc />
        public Task RunAsync(CancellationToken cancellationToken = default) =>
            Host.RunAsync(cancellationToken);

        /// <inheritdoc />
        public Task StartAsync(CancellationToken cancellationToken = default) =>
            Host.StartAsync(cancellationToken);

        /// <inheritdoc />
        public Task StopAsync(CancellationToken cancellationToken = default) =>
            Host.StopAsync(cancellationToken);

        /// <inheritdoc />
        public void Dispose() => Host.Dispose();
    }

    /// <summary>
    /// Configures and builds a Generic Host-backed Pantheon application.
    /// </summary>
    public sealed class DependencyInjectionApplicationBuilder :
        IApplicationBuilder<DependencyInjectionApplication>
    {
        private readonly HostApplicationBuilder builder;

        /// <summary>Creates a builder around a Generic Host application builder.</summary>
        /// <param name="builder">The host builder to wrap.</param>
        public DependencyInjectionApplicationBuilder(HostApplicationBuilder builder)
        {
            if (builder is null)
            {
                throw new PantheonPackageException(
                    "The host application builder cannot be null. Supply a HostApplicationBuilder.",
                    "PANTHEONMOD000018");
            }

            this.builder = builder;
        }

        /// <summary>The service collection used to configure the application.</summary>
        public IServiceCollection Services => builder.Services;

        /// <summary>The wrapped Generic Host application builder.</summary>
        public HostApplicationBuilder Builder => builder;

        /// <summary>Registers a hosted service as the application's entrypoint.</summary>
        /// <typeparam name="TEntryPoint">The hosted service to run with the host.</typeparam>
        /// <returns>This builder.</returns>
        public DependencyInjectionApplicationBuilder UseEntryPoint<TEntryPoint>()
            where TEntryPoint : class, IHostedService
        {
            Services.AddHostedService<TEntryPoint>();
            return this;
        }

        /// <summary>Creates a builder using the standard Generic Host defaults.</summary>
        /// <param name="args">Command-line arguments for host configuration.</param>
        /// <returns>A new application builder.</returns>
        public static DependencyInjectionApplicationBuilder CreateBuilder(string[]? args = null) =>
            new(Host.CreateApplicationBuilder(args ?? []));

        /// <inheritdoc />
        public DependencyInjectionApplication Build() => new(builder.Build());
    }
}