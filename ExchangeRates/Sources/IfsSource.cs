using System.IO;
using System.Linq;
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
    /// IFS, a network of exchange offices in Kyiv and Lviv (non-bank, NBU licensed). There is no API: each city page renders
    /// &lt;div class="rate-row"&gt;&lt;span class="rate-row__code"&gt;USD&lt;/span&gt; ... &lt;div class="buy"&gt;&lt;span class="rate-row__label"&gt;Купівля&lt;/span&gt;45.050&lt;/div&gt; ...
    /// inside &lt;div data-rates-panel data-rates-city="N"&gt;.
    /// </summary>
    public class IfsSource : HttpCurrencySource
    {
        private static readonly (string Url, string Name)[] Cities =
        {
            ("https://obminvalut.com.ua/", SourceListHelper.IfsKyiv),
            ("https://obminvalut.com.ua/lviv/", SourceListHelper.IfsLviv),
        };

        public IfsSource(IHttpClientFactory httpClientFactory) : base(httpClientFactory)
        {
        }

        public override async Task<List<CurrencyItem>> GetSourceAsync(CancellationToken cancellationToken = default)
        {
            var items = new List<CurrencyItem>();

            foreach (var (url, name) in Cities)
            {
                var html = await GetStringAsync(url, cancellationToken);
                var document = await new HtmlParser().ParseDocumentAsync(html, cancellationToken);

                // the value is the text after the label span, so the label is skipped
                static string Value(AngleSharp.Dom.IElement cell) =>
                    cell == null ? null : string.Concat(cell.ChildNodes.Where(n => n.NodeType == AngleSharp.Dom.NodeType.Text).Select(n => n.TextContent));

                var found = 0;

                foreach (var row in document.QuerySelectorAll("[data-rates-panel] .rate-row"))
                {
                    var currency = row.QuerySelector(".rate-row__code")?.TextContent.Trim();
                    if (!CurrencyTypes.RelatedCurrencyTypes.Contains(currency)) continue;

                    // a missing or empty pair is skipped, so no zero rates are stored
                    if (!TryParseRate(Value(row.QuerySelector(".buy")), out var buy) || !TryParseRate(Value(row.QuerySelector(".sell")), out var sell)) continue;

                    items.Add(new CurrencyItem(name) { Type = currency, Buy = buy, Sell = sell });
                    found++;
                }

                // nothing at all means the page structure has changed
                if (found == 0) throw new InvalidDataException($"No rates were found on {url}, the page structure may have changed.");
            }

            return items;
        }
    }
}
