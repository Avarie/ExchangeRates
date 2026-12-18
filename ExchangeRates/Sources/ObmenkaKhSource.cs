using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using AngleSharp.Dom;
using System.Threading.Tasks;
using ExchangeRates.Models;
using ExchangeRates.Helpers;
using AngleSharp.Html.Parser;
using System.Collections.Generic;

namespace ExchangeRates.Sources
{
    /// <summary>
    /// https://obmenka.kh.ua/ - rates are rendered as &lt;span class="buy|sell" name="usd_buy|usd_sale|..."&gt;
    /// </summary>
    public class ObmenkaKhSource : HttpCurrencySource
    {
        private const string Url = "https://obmenka.kh.ua/";

        public ObmenkaKhSource(IHttpClientFactory httpClientFactory) : base(httpClientFactory)
        {
        }

        public override async Task<List<CurrencyItem>> GetSourceAsync(CancellationToken cancellationToken = default)
        {
            var html = await GetStringAsync(Url, cancellationToken);
            var document = await new HtmlParser().ParseDocumentAsync(html, cancellationToken);

            // name attribute => element text, e.g. "usd_buy" => "44.00"
            var rates = document.QuerySelectorAll("span[name]")
                .Where(x => x.ClassName is "buy" or "sell")
                .GroupBy(x => x.GetAttribute("name"))
                .ToDictionary(x => x.Key, x => x.First().TextContent);

            var items = new[]
                {
                    GetItem(rates, SourceListHelper.ObmenkaRetail, CurrencyTypes.USD, "usd_buy", "usd_sale"),
                    GetItem(rates, SourceListHelper.ObmenkaWholesale, CurrencyTypes.USD, "usd_buy_wsale", "usd_sale_wsale"),

                    GetItem(rates, SourceListHelper.ObmenkaRetail, CurrencyTypes.EUR, "eur_buy", "eur_sale"),
                    GetItem(rates, SourceListHelper.ObmenkaWholesale, CurrencyTypes.EUR, "eur_buy_wsale", "eur_sale_wsale"),

                    GetItem(rates, SourceListHelper.ObmenkaRetail, CurrencyTypes.GBP, "gbp_buy", "gbp_sale"),
                    GetItem(rates, SourceListHelper.ObmenkaWholesale, CurrencyTypes.GBP, "gbp_buy_wsale", "gbp_sale_wsale"),
                }
                .Where(x => x is not null)
                .ToList();

            // nothing at all means the page structure has changed
            if (items.Count == 0) throw new InvalidDataException($"No rates were found on {Url}, the page structure may have changed.");

            return items;
        }

        /// <summary>
        /// Returns null when the pair is missing or empty on the page, so no zero rates are stored.
        /// </summary>
        private static CurrencyItem GetItem(IReadOnlyDictionary<string, string> rates, string name, string type, string buyName, string sellName)
        {
            if (!rates.TryGetValue(buyName, out var buyText) || !TryParseRate(buyText, out var buy)) return null;
            if (!rates.TryGetValue(sellName, out var sellText) || !TryParseRate(sellText, out var sell)) return null;

            return new CurrencyItem(name)
            {
                Buy = buy,
                Sell = sell,
                Type = type
            };
        }
    }
}
