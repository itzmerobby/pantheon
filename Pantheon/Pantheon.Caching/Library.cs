using Microsoft.Extensions.Caching.Distributed;

namespace Pantheon.Caching
{
    /// <summary>
    /// Represents a local or l1 cache.
    /// </summary>
    public interface ILocalCache : IDistributedCache {}

    /// <summary>
    /// Represents an external or l2 cache.
    /// </summary>
    public interface IExternalCache : IDistributedCache
    {
        /// <summary>Gets the remaining lifetime of a cache entry.</summary>
        /// <param name="key">The cache key.</param>
        /// <param name="cancellationToken">A token used to cancel the operation.</param>
        /// <returns>
        /// The remaining lifetime, <see langword="null"/> when the entry has no expiration,
        /// or zero when the key is no longer present.
        /// </returns>
        Task<TimeSpan?> GetTtlAsync(string key, CancellationToken cancellationToken = default);
    }
}