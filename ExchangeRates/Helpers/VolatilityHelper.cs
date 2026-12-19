using System;
using System.Collections.Generic;
using System.Linq;
using ExchangeRates.Models;
using ExchangeRates.Sources;

namespace ExchangeRates.Helpers
{
    /// <summary>
    /// Volatility = rolling standard deviation of daily returns:
    /// <code>
    /// r_d   = (p_d − p_prev) / p_prev                    per source (p_prev = its previous day with data, up to 3 days back),
    ///                                                    averaged over the sources that have a return on that day
    /// vol_d = sqrt( Σ (r_i − r̄)² / (n − 1) )             over the returns of the last <see cref="WindowDays"/> days
    /// </code>
    /// Returns are taken per source, so the set of sources on a day (a new source, a failed fetch, a source without
    /// some currency) does not change the result. The series is scaled to % of its maximum for the chart.
    /// </summary>
    public static class VolatilityHelper
    {
        /// <summary>The rolling window, in days</summary>
        public const int WindowDays = 7;

        /// <summary>Fewer daily returns in the window (the start of the range, days without data) give no value</summary>
        private const int MinReturnsInWindow = 4;

        /// <summary>The longest gap between two prices of a source that still gives a return</summary>
        private const int MaxGapDays = 3;

        /// <summary>The series has at least one value: there was enough data in the range to calculate it</summary>
        public static bool HasValues(ChartItem set) => set.data.Any(x => x.HasValue);

        public static decimal CalculateVolatilityPercentage(ChartItem set)
        {
            // the series has no value until the first window is filled
            var values = set.data.Where(x => x.HasValue).Select(x => x.Value).ToList();
            if (values.Count == 0) return 0;

            var max = values.Max() * 1.05m;
            var value = values.Last();

            if (max == 0) max = 0.01m;
            return value * 100 / max;
        }

        public static List<ChartItem> CalculateVolatility(AggregatedDataResult data)
        {
            var result = new List<ChartItem>();

            // items are daily buckets: Date is the label of its day
            var dayIndex = data.Dates
                .Select((date, index) => (date.Date, index))
                .ToDictionary(x => x.Date, x => x.index);

            foreach (var currency in CurrencyTypes.RelatedCurrencyTypes)
            {
                var returns = DailyReturns(data.Items.Where(x => x.Type == currency), dayIndex, data.Dates.Count);
                var volatility = RollingStandardDeviation(returns);

                // to % of the maximum: the chart compares the days of the range
                var max = volatility.Max() ?? 0;
                var percents = volatility
                    .Select(x => x.HasValue ? (decimal?)Math.Round((decimal)(max > 0 ? x.Value * 100 / max : 0), 2) : null)
                    .ToList();

                result.Add(AddCalculateVolatilityChart(percents, currency, CurrencyTypes.GetVolatilityColor(currency)));
            }

            return result;
        }

        /// <summary>The average return of each day over the sources that have that day and an earlier one within <see cref="MaxGapDays"/>; null if none.</summary>
        private static double?[] DailyReturns(IEnumerable<CurrencyItem> items, IReadOnlyDictionary<DateTime, int> dayIndex, int days)
        {
            var sums = new double[days];
            var counts = new int[days];

            foreach (var source in items.GroupBy(x => x.Name))
            {
                var byDay = source
                    .Where(x => dayIndex.ContainsKey(x.Date.Date))
                    .GroupBy(x => dayIndex[x.Date.Date])
                    .ToDictionary(g => g.Key, g => g.Last());

                var sourceDays = byDay.Keys.Order().ToList();

                for (var i = 1; i < sourceDays.Count; i++)
                {
                    var day = sourceDays[i];
                    var previousDay = sourceDays[i - 1];

                    // a short gap (the app or the source was down) gives one return over the gap, a long one gives none
                    if (day - previousDay > MaxGapDays) continue;

                    var current = byDay[day];
                    var previous = byDay[previousDay];

                    // the mid rate when both days have Buy and Sell; Buy otherwise (NBU, Wise have no Sell),
                    // so a Sell that appears or disappears is not taken as a price move
                    var bothSides = current.Sell > 0 && previous.Sell > 0;
                    var price = bothSides ? (current.Buy + current.Sell) / 2 : current.Buy;
                    var previousPrice = bothSides ? (previous.Buy + previous.Sell) / 2 : previous.Buy;

                    if (previousPrice <= 0 || price <= 0) continue;

                    sums[day] += (double)((price - previousPrice) / previousPrice);
                    counts[day]++;
                }
            }

            return sums.Select((sum, day) => counts[day] > 0 ? sum / counts[day] : (double?)null).ToArray();
        }

        /// <summary>Sample standard deviation of the returns in the window ending on each day.</summary>
        private static double?[] RollingStandardDeviation(double?[] returns)
        {
            var result = new double?[returns.Length];

            for (var day = 0; day < returns.Length; day++)
            {
                var window = returns
                    .Skip(Math.Max(0, day - WindowDays + 1))
                    .Take(Math.Min(WindowDays, day + 1))
                    .Where(x => x.HasValue)
                    .Select(x => x.Value)
                    .ToList();

                if (window.Count < MinReturnsInWindow) continue;

                var mean = window.Average();
                result[day] = Math.Sqrt(window.Sum(x => (x - mean) * (x - mean)) / (window.Count - 1));
            }

            return result;
        }

        private static ChartItem AddCalculateVolatilityChart(List<decimal?> list, string label, string color)
        => new ChartItem
            {
                label = label,
                borderColor = color,
                backgroundColor = color,
                fill = false,
                data = list,
                yAxisID = "y-axis-1"
            };
    }
}
