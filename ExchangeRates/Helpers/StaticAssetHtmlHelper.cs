using System;
using System.Linq;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.StaticAssets;
using Microsoft.Extensions.DependencyInjection;

namespace ExchangeRates.Helpers
{
    public static class StaticAssetHtmlHelper
    {
        /// <summary>
        /// The fingerprinted URL of a wwwroot file: "~/lib/chart.js/chart.umd.min.js" -> "/lib/chart.js/chart.umd.min.21ric69h8n.js".
        /// <para>
        /// MapStaticAssets serves fingerprinted URLs with "Cache-Control: max-age=31536000, immutable", so browsers don't
        /// even revalidate them, and a changed file gets a new URL. MVC views have no built-in way to get these URLs
        /// (WithStaticAssets() adds the asset list only to Razor Pages / components), so they are read from the static
        /// asset endpoints: their descriptor's "label" property is the original path. Unknown files are returned unchanged.
        /// </para>
        /// </summary>
        public static string Asset(this IHtmlHelper html, string path)
        {
            var httpContext = html.ViewContext.HttpContext;
            var relative = path.TrimStart('~').TrimStart('/');

            var route = httpContext.RequestServices.GetRequiredService<EndpointDataSource>().Endpoints
                .Select(e => e.Metadata.GetMetadata<StaticAssetDescriptor>())
                .Where(d => d is not null && d.Properties.Any(p => p.Name == "fingerprint"))
                .FirstOrDefault(d => d.Properties.Any(p => p.Name == "label" && string.Equals(p.Value, relative, StringComparison.OrdinalIgnoreCase)))
                ?.Route;

            return $"{httpContext.Request.PathBase}/{route ?? relative}";
        }
    }
}
