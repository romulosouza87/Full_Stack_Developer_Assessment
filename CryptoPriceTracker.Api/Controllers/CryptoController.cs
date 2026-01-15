using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using CryptoPriceTracker.Api.Services;
using CryptoPriceTracker.Api.Data;
using CryptoPriceTracker.Api.Models;

namespace CryptoPriceTracker.Api.Controllers
{
    [ApiController]
    [Route("api/crypto")]
    public class CryptoController : ControllerBase
    {
        private readonly CryptoPriceService _service;
        private readonly ApplicationDbContext _dbContext;
        private readonly ILogger<CryptoController> _logger;

        public CryptoController(CryptoPriceService service, ApplicationDbContext dbContext, ILogger<CryptoController> logger)
        {
            _service = service;
            _dbContext = dbContext;
            _logger = logger;
        }

        /// <summary>
        /// Triggers a price update by fetching prices from the CoinGecko API
        /// and saving them in the database through the service logic.
        /// </summary>
        /// <returns>200 OK with a confirmation message once done</returns>
        [HttpPost("update-prices")]
        public async Task<IActionResult> UpdatePrices()
        {
            try
            {
                await _service.UpdatePricesAsync();
                return Ok(new { message = "Prices updated successfully.", success = true });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating prices: {Message}", ex.Message);
                return StatusCode(500, new { message = $"Failed to update prices: {ex.Message}", success = false });
            }
        }

        /// <summary>
        /// Returns the latest prices per crypto asset.
        /// This allows the frontend to display the most recent data saved in the database.
        /// </summary>
        /// <returns>A list of assets with their latest recorded price, icon, and trend information</returns>
        [HttpGet("latest-prices")]
        public async Task<IActionResult> GetLatestPrices()
        {
            try
            {
                var latestPrices = await _dbContext.CryptoAssets
                    .Select(asset => new
                    {
                        asset.Id,
                        asset.Name,
                        asset.Symbol,
                        asset.ExternalId,
                        asset.IconUrl,
                        LatestPrice = asset.PriceHistory
                            .OrderByDescending(p => p.Date)
                            .Select(p => new
                            {
                                p.Price,
                                p.Date
                            })
                            .FirstOrDefault(),
                        PreviousPrice = asset.PriceHistory
                            .OrderByDescending(p => p.Date)
                            .Skip(1)
                            .Select(p => new
                            {
                                p.Price,
                                p.Date
                            })
                            .FirstOrDefault()
                    })
                    .ToListAsync();

                // Calculate trend for each asset
                var result = latestPrices.Select(asset => new
                {
                    asset.Id,
                    asset.Name,
                    asset.Symbol,
                    asset.ExternalId,
                    asset.IconUrl,
                    Price = asset.LatestPrice?.Price ?? 0,
                    Currency = "USD",
                    LastUpdated = asset.LatestPrice?.Date ?? DateTime.MinValue,
                    Trend = asset.LatestPrice != null && asset.PreviousPrice != null
                        ? CalculateTrend(asset.LatestPrice.Price, asset.PreviousPrice.Price)
                        : "➖", // No trend if no previous price
                    PercentageChange = asset.LatestPrice != null && asset.PreviousPrice != null
                        ? CalculatePercentageChange(asset.LatestPrice.Price, asset.PreviousPrice.Price)
                        : (decimal?)null
                }).ToList();

                return Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching latest prices: {Message}", ex.Message);
                return StatusCode(500, new { message = $"Failed to fetch latest prices: {ex.Message}", success = false });
            }
        }

        /// <summary>
        /// Calculates the trend indicator based on price comparison.
        /// </summary>
        private string CalculateTrend(decimal currentPrice, decimal previousPrice)
        {
            if (currentPrice > previousPrice)
                return "🔼";
            else if (currentPrice < previousPrice)
                return "🔽";
            else
                return "➖";
        }

        /// <summary>
        /// Calculates the percentage change between two prices.
        /// </summary>
        private decimal CalculatePercentageChange(decimal currentPrice, decimal previousPrice)
        {
            if (previousPrice == 0) return 0;
            return ((currentPrice - previousPrice) / previousPrice) * 100;
        }
    }
}
