using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Pantheon;
using Pantheon.Caching;
using Pantheon.DependencyInjection;

namespace Pantheon.Caching.InMemory
{
    /// <summary>
    /// Registers the .NET in-memory implementation of <see cref="Microsoft.Extensions.Caching.Distributed.IDistributedCache"/>.
    /// </summary>
    public sealed class InMemoryCachingModule :
        IModule<DependencyInjectionApplication, DependencyInjectionApplicationBuilder>
    {
        /// <inheritdoc />
        public Type[] Dependencies => [];

        /// <inheritdoc />
        public void ConfigureBuilder(DependencyInjectionApplicationBuilder builder)
        {
            ArgumentNullException.ThrowIfNull(builder);
            builder.Services.AddDistributedMemoryCache();
            var frameworkCacheRegistration = builder.Services.FirstOrDefault(
                descriptor =>
                    descriptor.ServiceType == typeof(IDistributedCache) &&
                    descriptor.ImplementationType == typeof(MemoryDistributedCache));
            if (frameworkCacheRegistration is not null)
            {
                builder.Services.Remove(frameworkCacheRegistration);
            }

            builder.Services.AddSingleton<MemoryDistributedCache>();
            builder.Services.AddSingleton<ILocalCache, InMemoryLocalCache>();
            builder.Services.AddSingleton<IDistributedCache>(
                services => services.GetRequiredService<ILocalCache>());
        }

        /// <inheritdoc />
        public void ConfigureApplication(DependencyInjectionApplication app)
        {
        }
    }

    internal sealed class InMemoryLocalCache : ILocalCache
    {
        private readonly MemoryDistributedCache cache;

        public InMemoryLocalCache(MemoryDistributedCache cache)
        {
            this.cache = cache;
        }

        public byte[]? Get(string key) => cache.Get(key);

        public Task<byte[]?> GetAsync(string key, CancellationToken token = default) =>
            cache.GetAsync(key, token);

        public void Set(string key, byte[] value, DistributedCacheEntryOptions options) =>
            cache.Set(key, value, options);

        public Task SetAsync(
            string key,
            byte[] value,
            DistributedCacheEntryOptions options,
            CancellationToken token = default) =>
            cache.SetAsync(key, value, options, token);

        public void Refresh(string key) => cache.Refresh(key);

        public Task RefreshAsync(string key, CancellationToken token = default) =>
            cache.RefreshAsync(key, token);

        public void Remove(string key) => cache.Remove(key);

        public Task RemoveAsync(string key, CancellationToken token = default) =>
            cache.RemoveAsync(key, token);
    }
}
