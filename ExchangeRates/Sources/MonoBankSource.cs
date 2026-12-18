using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using ExchangeRates.Models;
using ExchangeRates.Helpers;
using System.Collections.Generic;

namespace ExchangeRates.Sources
{
    /// <summary>
    /// https://api.monobank.ua/docs/ (public "currency" endpoint, refreshed at most once per 5 minutes)
    /// </summary>
    public class MonoBankSource : HttpCurrencySource
    {
        private const string Url = "https://api.monobank.ua/bank/currency";

        private class MonoBankItem
        {
            public int CurrencyCodeA { get; set; }
            public int CurrencyCodeB { get; set; }
            public long Date { get; set; }
            public decimal? RateBuy { get; set; }
            public decimal? RateSell { get; set; }
            public decimal? RateCross { get; set; }
        }

        public MonoBankSource(IHttpClientFactory httpClientFactory) : base(httpClientFactory)
        {
        }

        public override async Task<List<CurrencyItem>> GetSourceAsync(CancellationToken cancellationToken = default)
        {
            var result = await GetJsonAsync<MonoBankItem[]>(Url, cancellationToken);

            return result
                .Where(x =>
                        x.CurrencyCodeB == CurrencyCodes.UAH &&
                        CurrencyCodes.RelatedCurrencyTypes.Contains(x.CurrencyCodeA) &&
                        x.RateBuy > 0 && x.RateSell > 0
                        )
                .Select(x => new CurrencyItem(SourceListHelper.MonoBank)
                {
                    Type = CurrencyCodes.GetTypeByCode(x.CurrencyCodeA),
                    Buy = x.RateBuy.Value,
                    Sell = x.RateSell.Value
                })
                .ToList();
        }
    }
}
