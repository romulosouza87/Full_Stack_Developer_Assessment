using System.Text.Json;
using CryptoPriceTracker.Api.Data;
using CryptoPriceTracker.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace CryptoPriceTracker.Api.Services
{
    public class CryptoPriceService
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<CryptoPriceService> _logger;

        public CryptoPriceService(ApplicationDbContext dbContext, IHttpClientFactory httpClientFactory, ILogger<CryptoPriceService> logger)
        {
            _dbContext = dbContext;
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        /// <summary>
        /// Fetches cryptocurrency prices and icons from CoinGecko API for all existing coins in the database.
        /// Handles duplicate prevention by checking if a price entry already exists for the same asset within the same minute.
        /// This approach allows multiple updates per day while preventing rapid duplicate entries.
        /// </summary>
        public async Task UpdatePricesAsync()
        {
            try
            {
                // Fetch all crypto assets from database asynchronously
                var cryptoAssets = await _dbContext.CryptoAssets.ToListAsync();

                if (!cryptoAssets.Any())
                {
                    _logger.LogWarning("No crypto assets found in database.");
                    return;
                }

                // Build the API request with all coin IDs dynamically
                var coinIds = string.Join(",", cryptoAssets.Select(a => a.ExternalId));
                
                // Create HttpClient from factory
                var httpClient = _httpClientFactory.CreateClient();
                
                // Fetch prices using simple/price endpoint
                var priceUrl = $"https://api.coingecko.com/api/v3/simple/price?ids={coinIds}&vs_currencies=usd";
                var priceResponse = await httpClient.GetAsync(priceUrl);

                if (!priceResponse.IsSuccessStatusCode)
                {
                    _logger.LogError($"Failed to fetch prices from CoinGecko API. Status: {priceResponse.StatusCode}");
                    throw new HttpRequestException($"CoinGecko API returned status code: {priceResponse.StatusCode}");
                }

                var priceJson = await priceResponse.Content.ReadAsStringAsync();
                
                // Deserialize the price response: {"bitcoin":{"usd":50000},"ethereum":{"usd":3000}}
                var priceData = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(priceJson);

                if (priceData == null)
                {
                    _logger.LogError("Failed to deserialize price data from CoinGecko API.");
                    throw new InvalidOperationException("Price data deserialization returned null.");
                }

                // Fetch coin details including images using coins/markets endpoint
                var marketsUrl = $"https://api.coingecko.com/api/v3/coins/markets?vs_currency=usd&ids={coinIds}&order=market_cap_desc&per_page=250&page=1&sparkline=false";
                var marketsResponse = await httpClient.GetAsync(marketsUrl);

                Dictionary<string, string> iconUrls = new();
                if (marketsResponse.IsSuccessStatusCode)
                {
                    var marketsJson = await marketsResponse.Content.ReadAsStringAsync();
                    var marketsData = JsonSerializer.Deserialize<JsonElement[]>(marketsJson);
                    
                    if (marketsData != null)
                    {
                        foreach (var coin in marketsData)
                        {
                            if (coin.TryGetProperty("id", out var id) && coin.TryGetProperty("image", out var image))
                            {
                                iconUrls[id.GetString()] = image.GetString();
                            }
                        }
                    }
                }
                else
                {
                    _logger.LogWarning($"Failed to fetch market data (including icons) from CoinGecko API. Status: {marketsResponse.StatusCode}. Continuing without icons.");
                }

                var now = DateTime.UtcNow;
                var savedCount = 0;

                foreach (var asset in cryptoAssets)
                {
                    try
                    {
                        // Check if price data exists for this asset
                        if (!priceData.ContainsKey(asset.ExternalId))
                        {
                            _logger.LogWarning($"No price data found for asset: {asset.ExternalId}");
                            continue;
                        }

                        var coinPriceData = priceData[asset.ExternalId];
                        if (!coinPriceData.TryGetProperty("usd", out var usdPriceElement))
                        {
                            _logger.LogWarning($"No USD price found for asset: {asset.ExternalId}");
                            continue;
                        }

                        var newPrice = usdPriceElement.GetDecimal();

                        // Validate price
                        if (newPrice <= 0)
                        {
                            _logger.LogWarning($"Invalid price ({newPrice}) for asset: {asset.ExternalId}");
                            continue;
                        }

                        // Check for duplicate: prevent entries within the same minute
                        // This allows multiple updates per day while preventing rapid duplicates
                        var existingPrice = await _dbContext.CryptoPriceHistories
                            .Where(p => p.CryptoAssetId == asset.Id)
                            .OrderByDescending(p => p.Date)
                            .FirstOrDefaultAsync();

                        // Skip if a price was saved in the same minute (to prevent duplicates from rapid API calls)
                        if (existingPrice != null && 
                            (now - existingPrice.Date).TotalMinutes < 1)
                        {
                            _logger.LogInformation($"Skipping duplicate entry for {asset.ExternalId} - price already saved within the last minute.");
                            continue;
                        }

                        // Update icon URL if available
                        if (iconUrls.ContainsKey(asset.ExternalId) && !string.IsNullOrEmpty(iconUrls[asset.ExternalId]))
                        {
                            asset.IconUrl = iconUrls[asset.ExternalId];
                        }

                        // Create new price history entry
                        var priceHistory = new CryptoPriceHistory
                        {
                            CryptoAssetId = asset.Id,
                            Price = newPrice,
                            Date = now
                        };

                        _dbContext.CryptoPriceHistories.Add(priceHistory);
                        savedCount++;
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, $"Error processing asset {asset.ExternalId}: {ex.Message}");
                        // Continue processing other assets even if one fails
                    }
                }

                // Save all changes asynchronously
                await _dbContext.SaveChangesAsync();
                _logger.LogInformation($"Successfully saved {savedCount} price updates.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error in UpdatePricesAsync: {ex.Message}");
                throw;
            }
        }
    }
}
