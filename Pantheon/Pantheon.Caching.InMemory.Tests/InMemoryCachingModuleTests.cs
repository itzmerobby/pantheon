using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Pantheon;
using Pantheon.Caching;
using Pantheon.Caching.InMemory;
using Pantheon.DependencyInjection;
using Xunit;

namespace Pantheon.Caching.InMemory.Tests
{
    public sealed class InMemoryCachingModuleTests
    {
        [Fact]
        public async Task ConfigureBuilder_RegistersDistributedCacheImplementation()
        {
            var builder = DependencyInjectionApplicationBuilder.CreateBuilder([]);
            var module = new InMemoryCachingModule();
            module.ConfigureBuilder(builder);
            using var app = builder.Build();

            var localCache = app.Services.GetRequiredService<ILocalCache>();
            var cache = app.Services.GetRequiredService<IDistributedCache>();
            Assert.Same(localCache, cache);

            await cache.SetStringAsync("key", "value");

            Assert.Equal("value", await cache.GetStringAsync("key"));
        }
    }
}
