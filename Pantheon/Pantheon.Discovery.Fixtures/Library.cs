using Pantheon;
using Microsoft.Extensions.DependencyInjection;

namespace Pantheon.Discovery.Fixtures
{
    public sealed class CallingAssemblyFixtureApplication : IApplication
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

        private sealed class TestServiceProvider : IServiceProvider
        {
            public object? GetService(Type serviceType) => null;
        }
    }

    public sealed class CallingAssemblyFixtureApplicationBuilder :
        IApplicationBuilder<CallingAssemblyFixtureApplication>
    {
        public IServiceCollection Services { get; } = new ServiceCollection();

        public string? ConfiguredName { get; set; }

        public CallingAssemblyFixtureApplication Build() => new();
    }

    public sealed class CallingAssemblyConfiguredModule :
        IConfigurableModule<
            CallingAssemblyFixtureApplication,
            CallingAssemblyFixtureApplicationBuilder,
            CallingAssemblyFluentConfiguration>
    {
        public CallingAssemblyFluentConfiguration FluentConfiguration { get; } = new();

        public Type[] Dependencies => [];

        public void ConfigureBuilder(CallingAssemblyFixtureApplicationBuilder builder)
        {
            builder.ConfiguredName = FluentConfiguration.Name;
        }

        public void ConfigureApplication(CallingAssemblyFixtureApplication app)
        {
        }
    }

    public sealed class CallingAssemblyFluentConfiguration
    {
        public string? Name { get; set; }
    }
}
