using System;
using Serilog;
using Hangfire;
using System.Linq;
using System.Threading.Tasks;
using ExchangeRates.Service;
using ExchangeRates.Sources;
using ExchangeRates.Repository;
using System.Collections.Generic;

namespace ExchangeRates.Tasks
{
    public class GetSourceDataTask
    {
        private readonly IEnumerable<ICurrencyDataSource> _sources;
        private readonly ICurrencyRepository _currencyRepository;
        private readonly ChartDataCache _chartCache;

        public GetSourceDataTask(IEnumerable<ICurrencyDataSource> sources, ICurrencyRepository currencyRepository, ChartDataCache chartCache)
        {
            _sources = sources;
            _currencyRepository = currencyRepository;
            _chartCache = chartCache;
        }

        public async Task Run(IJobCancellationToken token)
        {
            token.ThrowIfCancellationRequested();

            Log.Information("GetSourceDataTask is started.");

            foreach (var source in _sources)
            {
                var sourceName = source.GetType().Name;
                Log.Information("   ... process source: {Source}", sourceName);

                try
                {
                    var items = await source.GetSourceAsync(token.ShutdownToken);

                    // a rate of 0 is never valid, keep it out of the database
                    foreach (var item in items.Where(x => x.Buy > 0)) _currencyRepository.Add(item);

                    Log.Information("   ... {Source}: {Count} items", sourceName, items.Count);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    Log.Error(ex, "   ... {Source} failed: {Message}", sourceName, ex.Message);
                }
            }

            _currencyRepository.Save();

            // the charts are cached until new rates arrive
            _chartCache.Clear();

            Log.Information("GetSourceDataTask is completed.");
        }
    }
}
