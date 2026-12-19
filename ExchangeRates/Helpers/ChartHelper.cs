using System;
using System.Linq;
using ExchangeRates.Models;
using ExchangeRates.Sources;
using System.Collections.Generic;

namespace ExchangeRates.Helpers
{
    public static class ChartHelper
    {
        /// <summary>
        /// One dataset per source. Every dataset has exactly one value per date of <paramref name="data"/>:
        /// the value, or null where the source has no data (before it started, after it stopped, outages).
        /// Chart.js matches values to labels by position, so the arrays must never be shorter than the labels.
        /// </summary>
        public static List<ChartItem> ChartDataSets(AggregatedDataResult data, string currency, RequestParams request, SettingSet parameter)
        {
            var set = data.Items.Where(x => x.Type == currency).ToList();
            var res = new List<KeyValuePair<string, List<decimal?>>>();
            var sources = data.SourceNames.OrderBy(x => x);

            foreach (var source in sources)
            {
                var sourceItems = set.Where(x => x.Name == source).ToList();

                // avoid unused source parts like NBU Sell. NBU SELL is always null for us.
                if (!sourceItems.Any() || (parameter.Key != Operation.Buy && sourceItems.All(x => x.Sell == 0))) continue;

                // aggregated items are already normalized to the dates of the axis (hour / day / month)
                var byDate = new Dictionary<DateTime, CurrencyItem>();
                foreach (var item in sourceItems) byDate[NormalizeDate(item.Date, request)] = item;

                var prices = data.Dates
                    .Select(date => byDate.TryGetValue(NormalizeDate(date, request), out var item) ? parameter.ValueFunc(item) : (decimal?)null)
                    .ToList();

                res.Add(new KeyValuePair<string, List<decimal?>>(source, prices));
            }

            var htmlColorSelector = 0;
            var dataSets = res.Select(x => new ChartItem
            {
                label = request.Operations.Count > 1 ? $"[{Operation.GetTitle(parameter.Key)}] {SourceListHelper.GetTitle(x.Key)}" : $"{SourceListHelper.GetTitle(x.Key)}",
                borderColor = ColorHelper.GetColor(parameter.Color, htmlColorSelector),
                backgroundColor = ColorHelper.GetColor(parameter.Color, htmlColorSelector++),
                fill = false,
                data = x.Value,
                yAxisID = "y-axis-1"
            });

            return dataSets.ToList();
        }

        private static DateTime NormalizeDate(DateTime date, RequestParams request) => request.ShouldDateBeHourly()
            ? new DateTime(date.Year, date.Month, date.Day, date.Hour, 0, 0)
            : date.Date;
    }
}
