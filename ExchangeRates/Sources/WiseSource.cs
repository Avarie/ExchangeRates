using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using ExchangeRates.Models;
using ExchangeRates.Helpers;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using Serilog;

namespace ExchangeRates.Sources
{
    /// <summary>
    /// Wise (UK), the rate it uses for money transfers. It is a single mid-market rate, so it is stored
    /// like NBU: Buy = rate, Sell = 0 (Sell/Diff charts skip it).
    /// No key: the endpoint is the one behind the public converter (https://wise.com/gb/currency-converter/),
    /// {"source":"USD","target":"UAH","value":45.05,"time":1797688622025}
    /// </summary>
    public class WiseSource : HttpCurrencySource
    {
        private const string UrlFormat = "https://wise.com/rates/live?source={0}&target=" + CurrencyTypes.UAH;

        private class LiveRate
        {
            [JsonPropertyName("value")]
            public decimal Value { get; set; }
        }

        public WiseSource(IHttpClientFactory httpClientFactory) : base(httpClientFactory)
        {
        }

        public override async Task<List<CurrencyItem>> GetSourceAsync(CancellationToken cancellationToken = default)
        {
            var items = new List<CurrencyItem>();

            // one request per currency: a failed currency is logged and skipped, the others are still saved
            foreach (var currency in CurrencyTypes.RelatedCurrencyTypes)
            {
                var url = string.Format(UrlFormat, currency);

                try
                {
                    var rate = await GetJsonAsync<LiveRate>(url, cancellationToken);

                    if (rate is not { Value: > 0 })
                    {
                        Log.Warning("Wise returned no {Currency}/UAH rate: {Url}", currency, url);
                        continue;
                    }

                    items.Add(new CurrencyItem(SourceListHelper.Wise) { Type = currency, Buy = rate.Value });
                }
                // a request timeout is skipped too, but not the job shutdown
                catch (Exception ex) when (ex is HttpRequestException or InvalidDataException
                                           || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
                {
                    Log.Warning(ex, "Wise {Currency}/UAH rate failed: {Url}", currency, url);
                }
            }

            if (items.Count == 0) throw new InvalidDataException("Wise returned no UAH rates at all, the endpoint may have changed.");

            return items;
        }
    }
}
