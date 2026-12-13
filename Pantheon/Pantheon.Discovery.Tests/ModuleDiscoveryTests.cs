using Pantheon.Discovery;
using Pantheon.Discovery.Fixtures;
using Pantheon.Common;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Pantheon.Discovery.Tests
{
    public sealed class ModuleDiscoveryTests
    {
        [Fact]
        public void DiscoverModules_FindsConcreteModulesAndDeduplicatesAssemblies()
        {
            var assembly = typeof(FirstModule).Assembly;

            var modules = ModuleDiscovery.DiscoverModules<TestApplication, TestApplicationBuilder>(
                [assembly, assembly]);

            Assert.Equal(7, modules.Count);
            Assert.Contains(modules, module => module is FirstModule);
            Assert.Contains(modules, module => module is SecondModule);
            Assert.Contains(modules, module => module is IndependentModule);
        }

        [Fact]
        public void DiscoverModules_UsesTheProvidedFactory()
        {
            var factoryCalls = 0;

            var modules = ModuleDiscovery.DiscoverModules<TestApplication, TestApplicationBuilder>(
                [typeof(FirstModule).Assembly],
                type =>
                {
                    factoryCalls++;
                    return (IModule<TestApplication, TestApplicationBuilder>)Activator.CreateInstance(type)!;
                });

            Assert.Equal(modules.Count, factoryCalls);
            Assert.NotEmpty(modules);
        }

        [Fact]
        public void DiscoverModules_AppliesConventionConfiguration()
        {
            var modules = ModuleDiscovery.DiscoverModules<TestApplication, TestApplicationBuilder>(
                [typeof(FirstModule).Assembly]);

            var configuredModule = Assert.IsType<DiscoveryConfiguredModule>(
                Assert.Single(modules, module => module is DiscoveryConfiguredModule));

            Assert.Equal("configured", configuredModule.FluentConfiguration.Name);
        }

        [Fact]
        public void AddModulesFromAssemblies_FindsConfigurationInCallingAssembly()
        {
            var builder = new CallingAssemblyFixtureApplicationBuilder();
            var application =
                new ModularApplication<CallingAssemblyFixtureApplication, CallingAssemblyFixtureApplicationBuilder>(builder);

            application.AddModulesFromAssemblies([typeof(CallingAssemblyConfiguredModule).Assembly]);
            application.Run();

            Assert.Equal("configured from calling assembly", builder.ConfiguredName);
        }

        [Fact]
        public void SortModules_PutsDependenciesBeforeDependents()
        {
            var modules = ModuleDependencySorter.SortModules<TestApplication, TestApplicationBuilder>(
                [new SecondModule(), new FirstModule(), new IndependentModule()]);

            Assert.Equal(
                [typeof(FirstModule), typeof(SecondModule), typeof(IndependentModule)],
                modules.Select(module => module.GetType()));
        }

        [Fact]
        public void SortModules_RejectsMissingDependencies()
        {
            var exception = Assert.Throws<PantheonPackageException>(
                () => ModuleDependencySorter.SortModules<TestApplication, TestApplicationBuilder>(
                    [new MissingDependencyModule()]));

            Assert.Equal("PANTHEONMOD000108", exception.Code);
        }

        [Fact]
        public void SortModules_RejectsDuplicateModuleTypes()
        {
            var exception = Assert.Throws<PantheonPackageException>(
                () => ModuleDependencySorter.SortModules<TestApplication, TestApplicationBuilder>(
                    [new FirstModule(), new FirstModule()]));

            Assert.Equal("PANTHEONMOD000104", exception.Code);
        }

        [Fact]
        public void SortModules_RejectsDependencyCycles()
        {
            var exception = Assert.Throws<PantheonPackageException>(
                () => ModuleDependencySorter.SortModules<TestApplication, TestApplicationBuilder>(
                    [new CyclicFirstModule(), new CyclicSecondModule()]));

            Assert.Equal("PANTHEONMOD000109", exception.Code);
        }

        public sealed class TestApplication : IApplication
        {
            public IServiceProvider Services { get; } = new TestServiceProvider();

            public void Run()
            {
            }

            public Task RunAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

            public Task StartAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

            public Task StopAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

            public void Dispose()
            {
            }
        }

        public sealed class TestApplicationBuilder : IApplicationBuilder<TestApplication>
        {
            public IServiceCollection Services { get; } = new ServiceCollection();

            public TestApplication Build() => new();
        }

        private sealed class TestServiceProvider : IServiceProvider
        {
            public object? GetService(Type serviceType) => null;
        }

        public sealed class FirstModule : IModule<TestApplication, TestApplicationBuilder>
        {
            public Type[] Dependencies => [];

            public void ConfigureBuilder(TestApplicationBuilder builder)
            {
            }

            public void ConfigureApplication(TestApplication app)
            {
            }
        }

        public sealed class SecondModule : IModule<TestApplication, TestApplicationBuilder>
        {
            public Type[] Dependencies => [typeof(FirstModule)];

            public void ConfigureBuilder(TestApplicationBuilder builder)
            {
            }

            public void ConfigureApplication(TestApplication app)
            {
            }
        }

        public sealed class IndependentModule : IModule<TestApplication, TestApplicationBuilder>
        {
            public Type[] Dependencies => [];

            public void ConfigureBuilder(TestApplicationBuilder builder)
            {
            }

            public void ConfigureApplication(TestApplication app)
            {
            }
        }

        public sealed class MissingDependencyModule : IModule<TestApplication, TestApplicationBuilder>
        {
            public Type[] Dependencies => [typeof(FirstModule)];

            public void ConfigureBuilder(TestApplicationBuilder builder)
            {
            }

            public void ConfigureApplication(TestApplication app)
            {
            }
        }

        public sealed class CyclicFirstModule : IModule<TestApplication, TestApplicationBuilder>
        {
            public Type[] Dependencies => [typeof(CyclicSecondModule)];

            public void ConfigureBuilder(TestApplicationBuilder builder)
            {
            }

            public void ConfigureApplication(TestApplication app)
            {
            }
        }

        public sealed class CyclicSecondModule : IModule<TestApplication, TestApplicationBuilder>
        {
            public Type[] Dependencies => [typeof(CyclicFirstModule)];

            public void ConfigureBuilder(TestApplicationBuilder builder)
            {
            }

            public void ConfigureApplication(TestApplication app)
            {
            }
        }
    }

    public sealed class DiscoveryConfiguredModule :
        IConfigurableModule<
            ModuleDiscoveryTests.TestApplication,
            ModuleDiscoveryTests.TestApplicationBuilder,
            DiscoveryFluentConfiguration>
    {
        public DiscoveryFluentConfiguration FluentConfiguration { get; } = new();

        public Type[] Dependencies => [];

        public void ConfigureBuilder(ModuleDiscoveryTests.TestApplicationBuilder builder)
        {
        }

        public void ConfigureApplication(ModuleDiscoveryTests.TestApplication app)
        {
        }
    }

    public sealed class DiscoveryConfiguredModuleConfiguration :
        IModuleConfiguration<DiscoveryFluentConfiguration>
    {
        public void Configure(DiscoveryFluentConfiguration fluentConfiguration)
        {
            fluentConfiguration.Name = "configured";
        }
    }

    public sealed class DiscoveryFluentConfiguration
    {
        public string? Name { get; set; }
    }
}
