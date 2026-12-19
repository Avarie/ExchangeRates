using System;
using Hangfire;
using Hangfire.Dashboard;
using Hangfire.SqlServer;
using ExchangeRates.Tasks;
using System.Globalization;
using ExchangeRates.Repository;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ExchangeRates
{
    public class Startup
    {
        public Startup(IConfiguration configuration)
        {
            Configuration = configuration;
        }

        public IConfiguration Configuration { get; }

        // This method gets called by the runtime. Use this method to add services to the container.
        public void ConfigureServices(IServiceCollection services)
        {
            services.AddControllersWithViews();

            services.RegisterImplementations();
            services.RegisterSources();

            var configurationSection = Configuration.GetSection("ConnectionStrings:CurrencyData");
            services.AddDbContext<CurrencyDbContext>(options => options.UseSqlServer(configurationSection.Value));

            services.AddHangfire(configuration =>
            {
                var options = new SqlServerStorageOptions
                {
                    PrepareSchemaIfNecessary = false,
                    QueuePollInterval = TimeSpan.FromMinutes(5)
                };

                configuration.UseSqlServerStorage(configurationSection.Value, options);
            });

            services.AddHangfireServer(options =>
            {
                options.WorkerCount = 1;
            });

            // One place for the localization setup: used by UseRequestLocalization() and by the EN/UA switch.
            // Culture providers (default order): ?culture= query string, the culture cookie, the browser Accept-Language.
            services.Configure<RequestLocalizationOptions>(options =>
            {
                // the order is the order of the EN | UA switch
                var supportedCultures = new[] { new CultureInfo("en"), new CultureInfo("uk") };

                options.DefaultRequestCulture = new RequestCulture("uk");
                options.SupportedCultures = supportedCultures;
                options.SupportedUICultures = supportedCultures;
            });
        }

        // This method gets called by the runtime. Use this method to configure the HTTP request pipeline.
        public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
        {
            if (env.IsDevelopment())
            {
                app.UseDeveloperExceptionPage();
            }
            else
            {
                app.UseExceptionHandler("/Data/Error");
                // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
                app.UseHsts();
            }

            // ip detection
            app.UseForwardedHeaders(new ForwardedHeadersOptions
            {
                ForwardedHeaders = ForwardedHeaders.XForwardedFor |
                                   ForwardedHeaders.XForwardedProto
            });

            app.UseRequestLocalization();

            app.UseHttpsRedirection();
            app.UseRouting();

            app.UseEndpoints(endpoints =>
            {
                // wwwroot files from the build manifest: pre-compressed (brotli / gzip) variants, ETags,
                // and long-term caching for versioned URLs (asp-append-version / fingerprints)
                endpoints.MapStaticAssets();

                endpoints.MapControllerRoute(
                        name: "default",
                        pattern: "{controller=Data}/{action=Index}/{id?}")
                    .WithStaticAssets();

                // an endpoint, not middleware after UseEndpoints: MapStaticAssets makes routing answer every
                // unknown POST with 405, so the dashboard's POST /hangfire/stats would never reach Hangfire
                endpoints.MapHangfireDashboard("/hangfire", new DashboardOptions
                {
                    Authorization = new[] { new LocalRequestsOnlyAuthorizationFilter() }
                });
            });

            GlobalJobFilters.Filters.Add(new AutomaticRetryAttribute { Attempts = 5 });
            HangfireJobScheduler.ScheduleJobs();
        }
    }
}