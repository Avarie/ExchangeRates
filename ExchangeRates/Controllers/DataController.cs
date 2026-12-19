using System;
using System.Linq;
using Newtonsoft.Json;
using System.Diagnostics;
using System.Globalization;
using ExchangeRates.Models;
using ExchangeRates.Helpers;
using ExchangeRates.Service;
using ExchangeRates.Sources;
using System.Threading.Tasks;
using ExchangeRates.Resources;
using Microsoft.AspNetCore.Mvc;
using ExchangeRates.Repository;
using Microsoft.AspNetCore.Http;
using System.Collections.Generic;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Localization;
using JsonSerializer = System.Text.Json.JsonSerializer;

namespace ExchangeRates.Controllers
{
    public class DataController : Controller
    {
        private readonly CurrencyService _service;
        private readonly ChartDataCache _chartCache;
        private readonly ICurrencyRepository _currencyRepository;
        private readonly IVisitorRepository _visitorRepository;

        public DataController(CurrencyService service, ICurrencyRepository currencyRepository, IVisitorRepository visitorRepository, ChartDataCache chartCache)
        {
            _service = service;
            _chartCache = chartCache;
            _currencyRepository = currencyRepository;
            _visitorRepository = visitorRepository;
        }

        public ChartResult GetData([FromBody] object data)
        {
            var request = JsonConvert.DeserializeObject<RequestParams>(JsonSerializer.Serialize(data));

            // only known values are cached, so a client can't fill the cache with arbitrary keys
            var knownOperations = WebParameters.Operations.Select(x => x.Key).ToList();
            var cacheable = Enum.IsDefined(request.Range)
                            && request.Currencies.All(CurrencyTypes.RelatedCurrencyTypes.Contains)
                            && request.Operations.All(knownOperations.Contains);

            if (!cacheable) return BuildChart(request);

            // one form per chart: no duplicates, server order, so ["USD","USD",...] or "EUR,USD" vs "USD,EUR"
            // can't create extra keys, and the cached chart always matches its key
            request.Currencies = CurrencyTypes.RelatedCurrencyTypes.Where(request.Currencies.Contains).ToList();
            request.Operations = knownOperations.Where(request.Operations.Contains).ToList();

            var key = $"chart:{CultureInfo.CurrentUICulture.Name}:{request.Range}:{string.Join(',', request.Currencies)}:{string.Join(',', request.Operations)}";
            return _chartCache.GetOrCreate(key, () => BuildChart(request));
        }

        private ChartResult BuildChart(RequestParams request)
        {
            var aggregated = _service.AggregateData(request.Range, request.Currencies.ToArray());

            RemoveUnstableBrokenSources(aggregated);

            var assets = new List<ChartItem>();

            foreach (var operation in request.Operations.Select(WebParameters.GetOperation))
            {
                foreach (var currency in request.Currencies)
                {
                    assets.AddRange(ChartHelper.ChartDataSets(aggregated, currency, request, operation));
                }
            }

            if (request.Operations.Contains("BUY"))
            {
                assets.Remove(assets.Find(x => x.label == SourceListHelper.ObmenkaWholesale));
            }

            return new ChartResult(Str.ChartTitle, aggregated.Dates.Select(request.FormatDate).ToList(), assets);
        }

        private static void RemoveUnstableBrokenSources(AggregatedDataResult aggregated)
        {
            aggregated.SourceNames.Remove(SourceListHelper.InvestingCom);
            aggregated.SourceNames.Remove(SourceListHelper.ObmenkaWholesale);
            aggregated.SourceNames.Remove(SourceListHelper.ObmenkaRetail);
        }

        public async Task<object> GetVolatility()
        {
            return new
            {
                title = Str.VolatilityTitle,
                labels = await GetPreparedJsonAsync(PreparedDataItemKeys.VolatilityLabels),
                datasets = await GetPreparedJsonAsync(PreparedDataItemKeys.VolatilityDataSets),
                percents = await GetPreparedJsonAsync(PreparedDataItemKeys.VolatilityPercents)
            };
        }

        /// <summary>An empty JSON array until PrepareDataTask has run: the page then hides the volatility block</summary>
        private async Task<string> GetPreparedJsonAsync(string key)
            => (await _currencyRepository.GetPreparedAsync(key))?.Data ?? "[]";

        [HttpPost]
        public IActionResult SetLanguage(string culture, string returnUrl,
            [FromServices] IOptions<RequestLocalizationOptions> localizationOptions)
        {
            var supported = localizationOptions.Value.SupportedUICultures?
                .FirstOrDefault(x => string.Equals(x.Name, culture, StringComparison.OrdinalIgnoreCase));

            if (supported is not null)
            {
                Response.Cookies.Append(
                    CookieRequestCultureProvider.DefaultCookieName,
                    CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(supported)),
                    new CookieOptions
                    {
                        Expires = DateTimeOffset.UtcNow.AddYears(1),
                        IsEssential = true,
                        SameSite = SameSiteMode.Lax
                    });
            }

            return LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl : "/");
        }

        public async Task<object> GerFinDi([FromBody] Dictionary<string, FingerPrintData> gerfin)
        {
            var ip = Request.HttpContext.Connection.RemoteIpAddress?.ToString();

            var result = _visitorRepository.Find(gerfin);

            _visitorRepository.CreateOrUpdate(result, gerfin, ip);

            _visitorRepository.Save();

            return _visitorRepository.GetAll().Select(x => x.LastVisit.Value.Date)
                .Count(x => x == DateTime.Today);
        }

        public IActionResult Index() => View();

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error() => View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}