using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Pantheon.Caching;
using Pantheon.Caching.Hybrid;
using Pantheon.Caching.InMemory;
using Pantheon.Caching.Redis;
using Pantheon.DependencyInjection;
using Xunit;

namespace Pantheon.Caching.Hybrid.Tests
{
    public sealed class HybridCacheTests
    {
        [Fact]
        public async Task GetAsync_BackfillsLocalCacheWithExternalTtl()
        {
            var localCache = new TestLocalCache();
            var externalCache = new TestExternalCache
            {
                Value = [1, 2, 3],
                Ttl = TimeSpan.FromSeconds(20)
            };
            var hybridCache = new HybridCache(localCache, externalCache);

            var value = await hybridCache.GetAsync("key");

            Assert.Equal(new byte[] { 1, 2, 3 }, value);
            Assert.Equal(value, localCache.Value);
            Assert.Equal(TimeSpan.FromSeconds(20), localCache.LastSetOptions?.AbsoluteExpirationRelativeToNow);
            Assert.Equal(1, externalCache.GetCalls);
        }

        [Fact]
        public async Task GetAsync_ReturnsLocalHitWithoutReadingExternalCache()
        {
            var localCache = new TestLocalCache { Value = [4, 5] };
            var externalCache = new TestExternalCache { Value = [1, 2, 3] };
            var hybridCache = new HybridCache(localCache, externalCache);

            var value = await hybridCache.GetAsync("key");

            Assert.Equal(new byte[] { 4, 5 }, value);
            Assert.Equal(0, externalCache.GetCalls);
        }

        [Fact]
        public async Task GetAsync_DoesNotBackfillAnExpiredExternalEntry()
        {
            var localCache = new TestLocalCache();
            var externalCache = new TestExternalCache
            {
                Value = [1, 2, 3],
                Ttl = TimeSpan.Zero
            };
            var hybridCache = new HybridCache(localCache, externalCache);

            var value = await hybridCache.GetAsync("key");

            Assert.Equal(new byte[] { 1, 2, 3 }, value);
            Assert.Null(localCache.Value);
        }

        [Fact]
        public async Task SetAsync_WritesExternalCacheBeforeLocalCache()
        {
            var localCache = new TestLocalCache();
            var externalCache = new TestExternalCache { Ttl = TimeSpan.FromSeconds(10) };
            var hybridCache = new HybridCache(localCache, externalCache);

            await hybridCache.SetAsync(
                "key",
                [7],
                new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(30)
                });

            Assert.Equal(new byte[] { 7 }, externalCache.Value);
            Assert.Equal(externalCache.Value, localCache.Value);
            Assert.Equal(
                TimeSpan.FromSeconds(10),
                localCache.LastSetOptions?.AbsoluteExpirationRelativeToNow);
        }

        [Fact]
        public void ProviderModules_RegisterDistinctCacheTypes_AndHybridAsDefault()
        {
            var builder = DependencyInjectionApplicationBuilder.CreateBuilder([]);
            var localModule = new InMemoryCachingModule();
            var externalModule = new RedisCachingModule();
            externalModule.FluentConfiguration.UseConnectionString("localhost:6379");
            localModule.ConfigureBuilder(builder);
            externalModule.ConfigureBuilder(builder);
            new HybridCachingModule().ConfigureBuilder(builder);
            using var app = builder.Build();

            var localCache = app.Services.GetRequiredService<ILocalCache>();
            var externalCache = app.Services.GetRequiredService<IExternalCache>();
            var hybridCache = app.Services.GetRequiredService<IDistributedCache>();

            Assert.NotSame(localCache, externalCache);
            Assert.IsType<HybridCache>(hybridCache);
            Assert.Contains(localCache, app.Services.GetServices<IDistributedCache>());
            Assert.Contains(externalCache, app.Services.GetServices<IDistributedCache>());
        }

        [Fact]
        public void HybridModule_RequiresExplicitLocalAndExternalCacheRegistrations()
        {
            var builder = DependencyInjectionApplicationBuilder.CreateBuilder([]);

            var exception = Assert.Throws<InvalidOperationException>(
                () => new HybridCachingModule().ConfigureBuilder(builder));

            Assert.Contains(typeof(ILocalCache).FullName!, exception.Message);
        }

        private abstract class TestCache : IDistributedCache
        {
            public byte[]? Value { get; set; }

            public DistributedCacheEntryOptions? LastSetOptions { get; private set; }

            public byte[]? Get(string key) => Value;

            public virtual Task<byte[]?> GetAsync(string key, CancellationToken token = default) =>
                Task.FromResult(Value);

            public void Set(string key, byte[] value, DistributedCacheEntryOptions options)
            {
                Value = value;
                LastSetOptions = options;
            }

            public Task SetAsync(
                string key,
                byte[] value,
                DistributedCacheEntryOptions options,
                CancellationToken token = default)
            {
                Set(key, value, options);
                return Task.CompletedTask;
            }

            public void Refresh(string key)
            {
            }

            public Task RefreshAsync(string key, CancellationToken token = default) =>
                Task.CompletedTask;

            public void Remove(string key) => Value = null;

            public Task RemoveAsync(string key, CancellationToken token = default)
            {
                Remove(key);
                return Task.CompletedTask;
            }
        }

        private sealed class TestLocalCache : TestCache, ILocalCache;

        private sealed class TestExternalCache : TestCache, IExternalCache
        {
            public TimeSpan? Ttl { get; init; }

            public int GetCalls { get; private set; }

            public override Task<byte[]?> GetAsync(string key, CancellationToken token = default)
            {
                GetCalls++;
                return base.GetAsync(key, token);
            }

            public Task<TimeSpan?> GetTtlAsync(string key, CancellationToken cancellationToken = default) =>
                Task.FromResult(Ttl);
        }
    }
}
