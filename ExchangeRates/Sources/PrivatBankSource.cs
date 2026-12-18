// Наличный курс ПриватБанка (в отделениях):
//
// GET XML: https://api.privatbank.ua/p24api/pubinfo?exchange&coursid=5
// GET JSON: https://api.privatbank.ua/p24api/pubinfo?json&exchange&coursid=5
// Безналичный курс ПриватБанка (конвертация по картам, Приват24, пополнение вкладов):
//
// GET XML: https://api.privatbank.ua/p24api/pubinfo?exchange&coursid=11
// GET JSON: https://api.privatbank.ua/p24api/pubinfo?exchange&json&coursid=11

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
    public class PrivatBankSource : HttpCurrencySource
    {
        private const string CashUrl = "https://api.privatbank.ua/p24api/pubinfo?json&exchange&coursid=5";
        private const string CashLessUrl = "https://api.privatbank.ua/p24api/pubinfo?exchange&json&coursid=11";

        private class PrivatItem
        {
            [JsonPropertyName("ccy")]
            public string CurrencyCode { get; set; }

            [JsonPropertyName("base_ccy")]
            public string BaseCurrencyCode { get; set; }

            [JsonPropertyName("buy")]
            public decimal Buy { get; set; }

            [JsonPropertyName("sale")]
            public decimal Sale { get; set; }
        }

        public PrivatBankSource(IHttpClientFactory httpClientFactory) : base(httpClientFactory)
        {
        }

        public override async Task<List<CurrencyItem>> GetSourceAsync(CancellationToken cancellationToken = default)
        {
            var items = await CurrencyItems(SourceListHelper.PrivatBankCash, CashUrl, cancellationToken);
            var cashLessItems = await CurrencyItems(SourceListHelper.PrivatBankCashLess, CashLessUrl, cancellationToken);

            items.AddRange(cashLessItems);
            return items;
        }

        private async Task<List<CurrencyItem>> CurrencyItems(string name, string url, CancellationToken cancellationToken)
        {
            var result = await GetJsonAsync<PrivatItem[]>(url, cancellationToken);

            return result
                .Where(x =>
                    x.BaseCurrencyCode == CurrencyTypes.UAH &&
                    CurrencyTypes.RelatedCurrencyTypes.Contains(x.CurrencyCode) &&
                    x.Buy > 0 && x.Sale > 0)
                .Select(x => new CurrencyItem(name) { Type = x.CurrencyCode, Buy = x.Buy, Sell = x.Sale })
                .ToList();
        }
    }
}
