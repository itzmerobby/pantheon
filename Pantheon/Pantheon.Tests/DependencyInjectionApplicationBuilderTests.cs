using Microsoft.Extensions.DependencyInjection;
using Pantheon.AspNet;
using Pantheon.Common;
using Xunit;

namespace Pantheon.Tests
{
    public sealed class ModularWebApplicationBuilderTests
    {
        [Fact]
        public void Build_ExposesRegisteredServicesAndEntryPoint()
        {
            var builder = ModularWebApplication.CreateBuilder([]);
            builder.Services.AddSingleton<TestService>();

            using var app = builder.Build();

            Assert.NotNull(app.Services.GetRequiredService<TestService>());
        }

        [Fact]
        public void Constructor_RejectsNullHostBuilder()
        {
            Assert.Throws<PantheonPackageException>(
                () => new ModularWebApplicationBuilder(null!));
        }

        private sealed class TestService;

    }
}
