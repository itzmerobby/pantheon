using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Pantheon;
using Pantheon.Caching;
using Pantheon.DependencyInjection;

namespace Pantheon.Caching.Hybrid
{
    /// <summary>
    /// Combines local and external distributed caches with read-through backfill.
    /// </summary>
    public sealed class HybridCache : IDistributedCache
    {
        private readonly ILocalCache localCache;
        private readonly IExternalCache externalCache;

        /// <summary>Creates a hybrid cache from its local and external tiers.</summary>
        /// <param name="localCache">The L1 cache.</param>
        /// <param name="externalCache">The L2 cache.</param>
        public HybridCache(ILocalCache localCache, IExternalCache externalCache)
        {
            ArgumentNullException.ThrowIfNull(localCache);
            ArgumentNullException.ThrowIfNull(externalCache);
            this.localCache = localCache;
            this.externalCache = externalCache;
        }

        /// <inheritdoc />
        public byte[]? Get(string key)
        {
            var value = localCache.Get(key);
            if (value is not null)
            {
                return value;
            }

            value = externalCache.Get(key);
            if (value is null)
            {
                return null;
            }

            var ttl = externalCache.GetTtlAsync(key).GetAwaiter().GetResult();
            BackfillLocal(key, value, ttl);
            return value;
        }

        /// <inheritdoc />
        public async Task<byte[]?> GetAsync(string key, CancellationToken token = default)
        {
            var value = await localCache.GetAsync(key, token).ConfigureAwait(false);
            if (value is not null)
            {
                return value;
            }

            value = await externalCache.GetAsync(key, token).ConfigureAwait(false);
            if (value is null)
            {
                return null;
            }

            var ttl = await externalCache.GetTtlAsync(key, token).ConfigureAwait(false);
            await BackfillLocalAsync(key, value, ttl, token).ConfigureAwait(false);
            return value;
        }

        /// <inheritdoc />
        public void Set(string key, byte[] value, DistributedCacheEntryOptions options)
        {
            externalCache.Set(key, value, options);
            var ttl = externalCache.GetTtlAsync(key).GetAwaiter().GetResult();
            SetLocalWithTtl(key, value, ttl);
        }

        /// <inheritdoc />
        public async Task SetAsync(
            string key,
            byte[] value,
            DistributedCacheEntryOptions options,
            CancellationToken token = default)
        {
            await externalCache.SetAsync(key, value, options, token).ConfigureAwait(false);
            var ttl = await externalCache.GetTtlAsync(key, token).ConfigureAwait(false);
            await SetLocalWithTtlAsync(key, value, ttl, token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public void Refresh(string key)
        {
            externalCache.Refresh(key);
            var value = localCache.Get(key);
            if (value is null)
            {
                return;
            }

            var ttl = externalCache.GetTtlAsync(key).GetAwaiter().GetResult();
            SetLocalWithTtl(key, value, ttl);
        }

        /// <inheritdoc />
        public async Task RefreshAsync(string key, CancellationToken token = default)
        {
            await externalCache.RefreshAsync(key, token).ConfigureAwait(false);
            var value = await localCache.GetAsync(key, token).ConfigureAwait(false);
            if (value is null)
            {
                return;
            }

            var ttl = await externalCache.GetTtlAsync(key, token).ConfigureAwait(false);
            await SetLocalWithTtlAsync(key, value, ttl, token).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public void Remove(string key)
        {
            localCache.Remove(key);
            externalCache.Remove(key);
        }

        /// <inheritdoc />
        public async Task RemoveAsync(string key, CancellationToken token = default)
        {
            await localCache.RemoveAsync(key, token).ConfigureAwait(false);
            await externalCache.RemoveAsync(key, token).ConfigureAwait(false);
        }

        private void BackfillLocal(string key, byte[] value, TimeSpan? ttl) =>
            SetLocalWithTtl(key, value, ttl);

        private async Task BackfillLocalAsync(
            string key,
            byte[] value,
            TimeSpan? ttl,
            CancellationToken token) =>
            await SetLocalWithTtlAsync(key, value, ttl, token).ConfigureAwait(false);

        private void SetLocalWithTtl(string key, byte[] value, TimeSpan? ttl)
        {
            if (ttl is { } timeToLive && timeToLive <= TimeSpan.Zero)
            {
                localCache.Remove(key);
                return;
            }

            localCache.Set(key, value, CreateEntryOptions(ttl));
        }

        private async Task SetLocalWithTtlAsync(
            string key,
            byte[] value,
            TimeSpan? ttl,
            CancellationToken token)
        {
            if (ttl is { } timeToLive && timeToLive <= TimeSpan.Zero)
            {
                await localCache.RemoveAsync(key, token).ConfigureAwait(false);
                return;
            }

            await localCache.SetAsync(key, value, CreateEntryOptions(ttl), token).ConfigureAwait(false);
        }

        private static DistributedCacheEntryOptions CreateEntryOptions(TimeSpan? ttl) =>
            ttl is null
                ? new DistributedCacheEntryOptions()
                : new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = ttl };
    }

    /// <summary>
    /// Registers the hybrid cache as the application's <see cref="IDistributedCache"/>.
    /// </summary>
    public sealed class HybridCachingModule :
        IModule<DependencyInjectionApplication, DependencyInjectionApplicationBuilder>
    {
        /// <inheritdoc />
        public Type[] Dependencies => [];

        /// <inheritdoc />
        public void ConfigureBuilder(DependencyInjectionApplicationBuilder builder)
        {
            ArgumentNullException.ThrowIfNull(builder);
            EnsureCacheIsRegistered<ILocalCache>(builder);
            EnsureCacheIsRegistered<IExternalCache>(builder);
            builder.Services.AddSingleton<HybridCache>();
            builder.Services.AddSingleton<IDistributedCache>(
                services => services.GetRequiredService<HybridCache>());
        }

        /// <inheritdoc />
        public void ConfigureApplication(DependencyInjectionApplication app)
        {
        }

        private static void EnsureCacheIsRegistered<TCache>(
            DependencyInjectionApplicationBuilder builder)
        {
            if (!builder.Services.Any(descriptor => descriptor.ServiceType == typeof(TCache)))
            {
                throw new InvalidOperationException(
                    $"No cache registration for '{typeof(TCache).FullName}' was found. " +
                    "Register its provider before the hybrid cache module.");
            }
        }
    }
}
