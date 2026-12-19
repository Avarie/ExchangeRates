using System;
using System.Threading;
using Microsoft.Extensions.Primitives;
using Microsoft.Extensions.Caching.Memory;

namespace ExchangeRates.Service
{
    /// <summary>
    /// In-memory cache for chart responses. The stored rates change only when GetSourceDataTask saves new data
    /// (hourly, in this process), so entries live until <see cref="Clear"/> is called after each fetch.
    /// The absolute expiration is only a safety net and keeps the relative ranges (D, T, W...) moving with time.
    /// </summary>
    public sealed class ChartDataCache
    {
        private static readonly TimeSpan MaxAge = TimeSpan.FromHours(1);

        private readonly IMemoryCache _cache;
        private CancellationTokenSource _reset = new();

        public ChartDataCache(IMemoryCache cache)
        {
            _cache = cache;
        }

        public T GetOrCreate<T>(string key, Func<T> factory)
        {
            return _cache.GetOrCreate(key, entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = MaxAge;
                entry.AddExpirationToken(new CancellationChangeToken(_reset.Token));
                return factory();
            });
        }

        /// <summary>Drops every cached chart (new rates were saved).</summary>
        public void Clear()
        {
            var previous = Interlocked.Exchange(ref _reset, new CancellationTokenSource());
            // not disposed on purpose: an entry being created right now may still register its token
            previous.Cancel();
        }
    }
}
