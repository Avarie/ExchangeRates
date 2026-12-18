using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using ExchangeRates.Models;
using ExchangeRates.Helpers;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace ExchangeRates.Sources
{
    /// <summary>
    /// WhiteBIT crypto exchange, USDT/UAH market: the market ("street") dollar rate.
    /// Public API, no key: https://docs.whitebit.com/api-reference/market-data/orderbook
    /// Best bid = the price the market buys USDT for (Buy), best ask = the price it sells for (Sell).
    /// </summary>
    public class WhiteBitSource : HttpCurrencySource
    {
        private const string Url = "https://whitebit.com/api/v4/public/orderbook/USDT_UAH?limit=1";

        private class OrderBook
        {
            /// <summary>[["46.92","991.61"], ...] - price, amount</summary>
            [JsonPropertyName("asks")]
            public string[][] Asks { get; set; }

            [JsonPropertyName("bids")]
            public string[][] Bids { get; set; }
        }

        public WhiteBitSource(IHttpClientFactory httpClientFactory) : base(httpClientFactory)
        {
        }

        public override async Task<List<CurrencyItem>> GetSourceAsync(CancellationToken cancellationToken = default)
        {
            var book = await GetJsonAsync<OrderBook>(Url, cancellationToken);

            var bid = book.Bids?.FirstOrDefault()?.FirstOrDefault();
            var ask = book.Asks?.FirstOrDefault()?.FirstOrDefault();

            if (!TryParseRate(bid, out var buy) || !TryParseRate(ask, out var sell))
            {
                throw new InvalidDataException($"{Url} returned no USDT_UAH bid/ask (bid: '{bid}', ask: '{ask}').");
            }

            return new List<CurrencyItem>
            {
                new CurrencyItem(SourceListHelper.WhiteBit) { Type = CurrencyTypes.USD, Buy = buy, Sell = sell }
            };
        }
    }
}
