using Microsoft.Extensions.Caching.StackExchangeRedis;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using Pantheon;
using Pantheon.Caching;
using Pantheon.DependencyInjection;

namespace Pantheon.Caching.Redis
{
    /// <summary>
    /// Configuration for a Pantheon Redis distributed-cache module.
    /// </summary>
    public sealed class RedisCachingFluentConfiguration
    {
        /// <summary>Gets the Redis connection string, if configured.</summary>
        public string? ConnectionString { get; private set; }

        /// <summary>Gets the optional cache key prefix.</summary>
        public string? InstanceName { get; private set; }

        /// <summary>Gets additional Redis cache options configuration.</summary>
        public Action<RedisCacheOptions>? OptionsConfiguration { get; private set; }

        /// <summary>Sets the Redis connection string.</summary>
        /// <param name="connectionString">The Redis connection string.</param>
        /// <returns>This configuration.</returns>
        public RedisCachingFluentConfiguration UseConnectionString(string connectionString)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
            ConnectionString = connectionString;
            return this;
        }

        /// <summary>Sets the prefix applied to cache keys.</summary>
        /// <param name="instanceName">The key prefix.</param>
        /// <returns>This configuration.</returns>
        public RedisCachingFluentConfiguration UseInstanceName(string instanceName)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(instanceName);
            InstanceName = instanceName;
            return this;
        }

        /// <summary>Adds additional Redis cache options configuration.</summary>
        /// <param name="configureOptions">The options configuration callback.</param>
        /// <returns>This configuration.</returns>
        public RedisCachingFluentConfiguration ConfigureOptions(
            Action<RedisCacheOptions> configureOptions)
        {
            ArgumentNullException.ThrowIfNull(configureOptions);
            OptionsConfiguration += configureOptions;
            return this;
        }
    }

    /// <summary>
    /// Registers Redis as the implementation of <see cref="Microsoft.Extensions.Caching.Distributed.IDistributedCache"/>.
    /// </summary>
    public sealed class RedisCachingModule :
        IConfigurableModule<
            DependencyInjectionApplication,
            DependencyInjectionApplicationBuilder,
            RedisCachingFluentConfiguration>
    {
        /// <inheritdoc />
        public RedisCachingFluentConfiguration FluentConfiguration { get; } = new();

        /// <inheritdoc />
        public Type[] Dependencies => [];

        /// <inheritdoc />
        public void ConfigureBuilder(DependencyInjectionApplicationBuilder builder)
        {
            ArgumentNullException.ThrowIfNull(builder);

            var connectionString = FluentConfiguration.ConnectionString
                ?? throw new InvalidOperationException(
                    "A connection string was not configured for the Redis distributed cache.");

            builder.Services.AddStackExchangeRedisCache(options =>
            {
                options.Configuration = connectionString;
                options.InstanceName = FluentConfiguration.InstanceName;
                FluentConfiguration.OptionsConfiguration?.Invoke(options);
            });
            var frameworkCacheRegistration = builder.Services.FirstOrDefault(
                descriptor =>
                    descriptor.ServiceType == typeof(IDistributedCache) &&
                    descriptor.ImplementationType == typeof(RedisCache));
            if (frameworkCacheRegistration is not null)
            {
                builder.Services.Remove(frameworkCacheRegistration);
            }

            builder.Services.AddSingleton<RedisCache>();
            builder.Services.AddSingleton<IExternalCache, RedisExternalCache>();
            builder.Services.AddSingleton<IDistributedCache>(
                services => services.GetRequiredService<IExternalCache>());
        }

        /// <inheritdoc />
        public void ConfigureApplication(DependencyInjectionApplication app)
        {
        }
    }

    internal sealed class RedisExternalCache : IExternalCache, IDisposable
    {
        private readonly RedisCache cache;
        private readonly Lazy<IConnectionMultiplexer> connectionMultiplexer;
        private readonly string instanceName;

        public RedisExternalCache(
            RedisCache cache,
            IOptions<RedisCacheOptions> options)
        {
            this.cache = cache;
            instanceName = options.Value.InstanceName ?? string.Empty;
            connectionMultiplexer = new Lazy<IConnectionMultiplexer>(() =>
            {
                var configuration = options.Value.ConfigurationOptions
                    ?? ConfigurationOptions.Parse(options.Value.Configuration
                        ?? throw new InvalidOperationException(
                            "A Redis connection configuration is required to read cache entry TTL."));
                return ConnectionMultiplexer.Connect(configuration);
            });
        }

        public byte[]? Get(string key) => cache.Get(key);

        public Task<byte[]?> GetAsync(string key, CancellationToken token = default) =>
            cache.GetAsync(key, token);

        public async Task<TimeSpan?> GetTtlAsync(string key, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var database = connectionMultiplexer.Value.GetDatabase();
            var redisKey = instanceName + key;
            var ttl = await database.KeyTimeToLiveAsync(redisKey)
                .WaitAsync(cancellationToken)
                .ConfigureAwait(false);

            if (ttl is not null)
            {
                return ttl;
            }

            var isKeyPresent = await database.KeyExistsAsync(redisKey)
                .WaitAsync(cancellationToken)
                .ConfigureAwait(false);
            return isKeyPresent ? null : TimeSpan.Zero;
        }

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

        public void Dispose()
        {
            if (connectionMultiplexer.IsValueCreated)
            {
                connectionMultiplexer.Value.Dispose();
            }
        }
    }
}
