using System;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Globalization;
using System.Threading.Tasks;
using ExchangeRates.Models;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace ExchangeRates.Sources
{
    /// <summary>
    /// Base for sources that download their data over HTTP.
    /// Uses the shared named <see cref="HttpClient"/> from <see cref="IHttpClientFactory"/>
    /// and turns transport problems (non-2xx status, empty body, unexpected JSON) into descriptive exceptions.
    /// </summary>
    public abstract class HttpCurrencySource : ICurrencyDataSource
    {
        public const string HttpClientName = "CurrencySources";

        private const int MaxContentInMessage = 300;

        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
        {
            // e.g. PrivatBank returns rates as strings: "buy":"44.90000"
            NumberHandling = JsonNumberHandling.AllowReadingFromString
        };

        private readonly IHttpClientFactory _httpClientFactory;

        protected HttpCurrencySource(IHttpClientFactory httpClientFactory)
        {
            _httpClientFactory = httpClientFactory;
        }

        public abstract Task<List<CurrencyItem>> GetSourceAsync(CancellationToken cancellationToken = default);

        protected async Task<string> GetStringAsync(string url, CancellationToken cancellationToken)
        {
            var client = _httpClientFactory.CreateClient(HttpClientName);

            using var response = await client.GetAsync(url, cancellationToken);
            var content = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                throw new HttpRequestException(
                    $"GET {url} returned {(int)response.StatusCode} {response.ReasonPhrase}: {Truncate(content)}",
                    null,
                    response.StatusCode);
            }

            if (string.IsNullOrWhiteSpace(content))
            {
                throw new InvalidDataException($"GET {url} returned an empty body.");
            }

            return content;
        }

        protected async Task<T> GetJsonAsync<T>(string url, CancellationToken cancellationToken)
        {
            var content = await GetStringAsync(url, cancellationToken);

            try
            {
                return JsonSerializer.Deserialize<T>(content, JsonOptions)
                       ?? throw new InvalidDataException($"GET {url} returned JSON null.");
            }
            catch (JsonException ex)
            {
                throw new InvalidDataException($"GET {url} returned unexpected JSON: {Truncate(content)}", ex);
            }
        }

        /// <summary>
        /// Culture independent parsing: sources always use '.' as the decimal separator.
        /// Returns false for empty, non-numeric, zero or negative values.
        /// </summary>
        protected static bool TryParseRate(string text, out decimal value)
        {
            return decimal.TryParse(text?.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out value)
                   && value > 0;
        }

        private static string Truncate(string text) =>
            text is { Length: > MaxContentInMessage } ? text[..MaxContentInMessage] + "..." : text;
    }
}
