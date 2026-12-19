using System;
using System.Linq;
using ExchangeRates.Models;
using ExchangeRates.Sources;
using ExchangeRates.Repository;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;
using Range = ExchangeRates.Models.Range;

namespace ExchangeRates.Service
{
    /// <summary>
    /// Aggregates the stored rates into the time buckets of a chart range:
    /// <list type="bullet">
    /// <item>D, T - hourly buckets, the last value of each hour</item>
    /// <item>W, M - daily buckets, the last value of each day</item>
    /// <item>Y - weekly buckets, the average of each week (calculated by SQL Server)</item>
    /// <item>A - monthly buckets, the average of each month (calculated by SQL Server)</item>
    /// </list>
    /// Each range is read with a single query instead of one query per bucket.
    /// </summary>
    public class CurrencyService
    {
        private const int HoursInWeek = 24 * 7;

        private readonly ICurrencyRepository _repository;

        public CurrencyService(ICurrencyRepository repository)
        {
            _repository = repository;
        }

        /// <summary>The columns the aggregation needs (Id is not loaded)</summary>
        private sealed record Rate(DateTime Date, string Type, string Name, decimal Buy, decimal Sell);

        private static DateTime GetFromDate(Range range) => range switch
        {
            Range.D => DateTime.Now.AddDays(-1),
            Range.T => DateTime.Now.AddDays(-3),
            Range.W => DateTime.Now.AddDays(-7),
            Range.M => DateTime.Now.AddMonths(-1),
            Range.Y => DateTime.Now.AddMonths(-12),
            _ => DateTime.MinValue,
        };

        private static DateTime TruncateToHour(DateTime dt) => new(dt.Year, dt.Month, dt.Day, dt.Hour, 0, 0);
        private static DateTime HourLabel(DateTime dt) => TruncateToHour(dt);
        private static DateTime DayLabel(DateTime dt) => new(dt.Year, dt.Month, dt.Day, 12, 0, 0);
        private static DateTime MonthLabel(int year, int month) => new(year, month, 1, 12, 0, 0);

        public AggregatedDataResult AggregateData(Range range, string[] currencyTypes)
        {
            currencyTypes ??= CurrencyTypes.RelatedCurrencyTypes;
            var fromDate = GetFromDate(range);

            // a rate of 0 is never valid (old Obmenka / Investing.com rows), keep it out of charts and volatility
            var query = _repository.GetAll()
                .AsNoTracking()
                .Where(x => x.Date >= fromDate && currencyTypes.Contains(x.Type) && x.Buy > 0);

            var result = range switch
            {
                Range.D or Range.T => LastValues(query, TimeSpan.FromHours(1), HourLabel),
                Range.W or Range.M => LastValues(query, TimeSpan.FromDays(1), DayLabel),
                Range.Y => WeeklyAverages(query),
                _ => MonthlyAverages(query)
            };

            result.SourceNames = result.Items.Select(x => x.Name).Distinct().ToList();
            return result;
        }

        /// <summary>Buckets of <paramref name="step"/> starting at the first hour with data; the last value of each source wins.</summary>
        private static AggregatedDataResult LastValues(IQueryable<CurrencyItem> query, TimeSpan step, Func<DateTime, DateTime> label)
        {
            var rows = query
                .Select(x => new Rate(x.Date, x.Type, x.Name, x.Buy, x.Sell))
                .ToList();

            if (rows.Count == 0) return new AggregatedDataResult();

            var start = TruncateToHour(rows.Min(x => x.Date));
            var end = TruncateToHour(rows.Max(x => x.Date));
            var count = (int)((end - start).Ticks / step.Ticks) + 1;

            var result = new AggregatedDataResult();
            for (var i = 0; i < count; i++) result.Dates.Add(label(start + step * i));

            var buckets = rows
                .GroupBy(x => new { Bucket = (int)((x.Date - start).Ticks / step.Ticks), x.Type, x.Name })
                .Select(g =>
                {
                    var last = g.MaxBy(x => x.Date);
                    return new CurrencyItem(g.Key.Name)
                    {
                        Date = result.Dates[g.Key.Bucket],
                        Type = g.Key.Type,
                        Buy = last.Buy,
                        Sell = last.Sell
                    };
                });

            result.Items.AddRange(buckets);
            return result;
        }

        /// <summary>7-day buckets starting at the first hour with data, averaged by SQL Server.</summary>
        private static AggregatedDataResult WeeklyAverages(IQueryable<CurrencyItem> query)
        {
            var bounds = query
                .GroupBy(_ => 1)
                .Select(g => new { Min = g.Min(x => x.Date), Max = g.Max(x => x.Date) })
                .FirstOrDefault();

            if (bounds is null) return new AggregatedDataResult();

            var start = TruncateToHour(bounds.Min);
            var count = HoursBetween(start, bounds.Max) / HoursInWeek + 1;

            var groups = query
                .GroupBy(x => new { Week = EF.Functions.DateDiffHour(start, x.Date) / HoursInWeek, x.Type, x.Name })
                .Select(g => new { g.Key.Week, g.Key.Type, g.Key.Name, Buy = g.Average(x => x.Buy), Sell = g.Average(x => x.Sell) })
                .ToList();

            // the hourly job may have added a row between the two queries
            if (groups.Count > 0) count = Math.Max(count, groups.Max(x => x.Week) + 1);

            var result = new AggregatedDataResult();
            for (var i = 0; i < count; i++) result.Dates.Add(DayLabel(start.AddDays(7 * i)));

            result.Items.AddRange(groups.Select(g => new CurrencyItem(g.Name)
            {
                Date = result.Dates[g.Week],
                Type = g.Type,
                Buy = g.Buy,
                Sell = g.Sell
            }));

            return result;
        }

        /// <summary>Calendar months, averaged by SQL Server.</summary>
        private static AggregatedDataResult MonthlyAverages(IQueryable<CurrencyItem> query)
        {
            var groups = query
                .GroupBy(x => new { x.Date.Year, x.Date.Month, x.Type, x.Name })
                .Select(g => new { g.Key.Year, g.Key.Month, g.Key.Type, g.Key.Name, Buy = g.Average(x => x.Buy), Sell = g.Average(x => x.Sell) })
                .ToList();

            if (groups.Count == 0) return new AggregatedDataResult();

            var first = groups.Min(x => new DateTime(x.Year, x.Month, 1));
            var last = groups.Max(x => new DateTime(x.Year, x.Month, 1));

            var result = new AggregatedDataResult();
            for (var month = first; month <= last; month = month.AddMonths(1)) result.Dates.Add(MonthLabel(month.Year, month.Month));

            result.Items.AddRange(groups.Select(g => new CurrencyItem(g.Name)
            {
                Date = MonthLabel(g.Year, g.Month),
                Type = g.Type,
                Buy = g.Buy,
                Sell = g.Sell
            }));

            return result;
        }

        /// <summary>The same hour count SQL Server's DATEDIFF(hour, ...) gives, for a start that is truncated to the hour.</summary>
        private static int HoursBetween(DateTime start, DateTime end) => (int)((end - start).Ticks / TimeSpan.TicksPerHour);
    }
}
