using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Pantheon.Caching;
using Pantheon.Caching.Redis;
using Pantheon.DependencyInjection;
using Xunit;

namespace Pantheon.Caching.Redis.Tests
{
    public sealed class RedisCachingModuleTests
    {
        [Fact]
        public void ConfigureBuilder_RequiresConnectionString()
        {
            var builder = DependencyInjectionApplicationBuilder.CreateBuilder([]);
            var module = new RedisCachingModule();

            Assert.Throws<InvalidOperationException>(() => module.ConfigureBuilder(builder));
        }

        [Fact]
        public void ConfigureBuilder_RegistersDistributedCacheImplementation()
        {
            var builder = DependencyInjectionApplicationBuilder.CreateBuilder([]);
            var module = new RedisCachingModule();
            module.FluentConfiguration.UseConnectionString("localhost:6379");
            module.ConfigureBuilder(builder);
            using var app = builder.Build();

            var externalCache = app.Services.GetRequiredService<IExternalCache>();
            var distributedCache = app.Services.GetRequiredService<IDistributedCache>();

            Assert.Same(externalCache, distributedCache);
        }
    }
}
