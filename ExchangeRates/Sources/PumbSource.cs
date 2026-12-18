using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using ExchangeRates.Models;
using ExchangeRates.Helpers;
using AngleSharp.Html.Parser;
using System.Collections.Generic;

namespace ExchangeRates.Sources
{
    /// <summary>
    /// PUMB bank, branch rates. There is no API: the rates page renders them as
    /// &lt;td data-currency-USDBuy&gt;45.20&lt;/td&gt;, &lt;td data-currency-USDSell&gt;45.80&lt;/td&gt;, ...
    /// </summary>
    public class PumbSource : HttpCurrencySource
    {
        private const string Url = "https://about.pumb.ua/info/currency_converter";

        private static readonly string[] Currencies = { CurrencyTypes.USD, CurrencyTypes.EUR };

        public PumbSource(IHttpClientFactory httpClientFactory) : base(httpClientFactory)
        {
        }

        public override async Task<List<CurrencyItem>> GetSourceAsync(CancellationToken cancellationToken = default)
        {
            var html = await GetStringAsync(Url, cancellationToken);
            var document = await new HtmlParser().ParseDocumentAsync(html, cancellationToken);

            // HTML attribute names are case-insensitive: the parser keeps them lower-cased
            string Rate(string currency, string operation) =>
                document.QuerySelector($"[data-currency-{currency.ToLowerInvariant()}{operation}]")?.TextContent;

            var items = new List<CurrencyItem>();

            foreach (var currency in Currencies)
            {
                // a missing or empty pair is skipped, so no zero rates are stored
                if (!TryParseRate(Rate(currency, "buy"), out var buy) || !TryParseRate(Rate(currency, "sell"), out var sell)) continue;

                items.Add(new CurrencyItem(SourceListHelper.Pumb) { Type = currency, Buy = buy, Sell = sell });
            }

            // nothing at all means the page structure has changed
            if (items.Count == 0) throw new InvalidDataException($"No rates were found on {Url}, the page structure may have changed.");

            return items;
        }
    }
}
