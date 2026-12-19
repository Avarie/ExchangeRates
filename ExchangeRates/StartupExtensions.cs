using System;
using ExchangeRates.Service;
using ExchangeRates.Sources;
using ExchangeRates.Repository;
using Microsoft.Extensions.DependencyInjection;

namespace ExchangeRates
{
    public static class StartupExtensions
    {
        public static void RegisterImplementations(this IServiceCollection services)
        {
            services.AddScoped<ICurrencyRepository, CurrencyRepository>();
            services.AddScoped<IVisitorRepository, VisitorRepository>();
            services.AddScoped<CurrencyService, CurrencyService>();

            services.AddMemoryCache();
            services.AddSingleton<ChartDataCache>();
        }

        public static void RegisterSources(this IServiceCollection services)
        {
            services.AddHttpClient(HttpCurrencySource.HttpClientName, client =>
            {
                client.Timeout = TimeSpan.FromSeconds(30);
                client.DefaultRequestHeaders.UserAgent.ParseAdd("ExchangeRates/1.0");
            });

            services.AddScoped<ICurrencyDataSource, ObmenkaKhSource>();
            services.AddScoped<ICurrencyDataSource, PrivatBankSource>();
            services.AddScoped<ICurrencyDataSource, NbuBankSource>();
            services.AddScoped<ICurrencyDataSource, MonoBankSource>();
            services.AddScoped<ICurrencyDataSource, PumbSource>();
            services.AddScoped<ICurrencyDataSource, WhiteBitSource>();
            services.AddScoped<ICurrencyDataSource, IfsSource>();
            services.AddScoped<ICurrencyDataSource, WiseSource>();
        }
    }
}