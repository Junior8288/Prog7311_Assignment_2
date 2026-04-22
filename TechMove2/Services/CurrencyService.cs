using System.Text.Json;
using TechMove2.Models;

namespace TechMove2.Services
{
    public interface ICurrencyService
    {
        Task<decimal> GetUsdToZarRateAsync();
        decimal ConvertUsdToZar(decimal usdAmount, decimal rate);
    }

    public class CurrencyService : ICurrencyService
    {
        private readonly HttpClient _httpClient;
        private readonly ILogger<CurrencyService> _logger;
        private readonly IConfiguration _config;

        // Simple in-memory cache so we don't spam the free API
        private static decimal _cachedRate = 0m;
        private static DateTime _cacheExpiry = DateTime.MinValue;

        public CurrencyService(HttpClient httpClient, ILogger<CurrencyService> logger, IConfiguration config)
        {
            _httpClient = httpClient;
            _logger = logger;
            _config = config;
        }

        public async Task<decimal> GetUsdToZarRateAsync()
        {
        
            if (_cachedRate > 0 && DateTime.UtcNow < _cacheExpiry)
                return _cachedRate;

            try
            {
                // Using Open.er-api.com — free, no key required
                var url = "https://open.er-api.com/v6/latest/USD";
                var response = await _httpClient.GetAsync(url);
                response.EnsureSuccessStatusCode();

                var json = await response.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(json);

                var rate = doc.RootElement
                    .GetProperty("rates")
                    .GetProperty("ZAR")
                    .GetDecimal();

                _cachedRate = rate;
                _cacheExpiry = DateTime.UtcNow.AddHours(1);

                _logger.LogInformation("Fetched live USD→ZAR rate: {Rate}", rate);
                return rate;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not fetch live exchange rate. Using fallback rate.");
               
                return _cachedRate > 0 ? _cachedRate : 18.50m;
            }
        }

        public decimal ConvertUsdToZar(decimal usdAmount, decimal rate)
        {
            if (rate <= 0) throw new ArgumentException("Exchange rate must be greater than zero.", nameof(rate));
            if (usdAmount < 0) throw new ArgumentException("USD amount cannot be negative.", nameof(usdAmount));
            return Math.Round(usdAmount * rate, 2);
        }
    }
}
