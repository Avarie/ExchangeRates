using System.Threading;
using System.Threading.Tasks;
using ExchangeRates.Models;
using System.Collections.Generic;

namespace ExchangeRates.Sources
{
    public interface ICurrencyDataSource
    {
        Task<List<CurrencyItem>> GetSourceAsync(CancellationToken cancellationToken = default);
    }
}
