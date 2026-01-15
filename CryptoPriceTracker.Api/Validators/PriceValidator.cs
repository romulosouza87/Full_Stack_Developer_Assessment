namespace CryptoPriceTracker.Api.Validators
{
    public class PriceValidator
    {
        /// <summary>
        /// Validates whether a price should be saved based on business rules.
        /// Assumption: We allow multiple price entries per day, but prevent exact duplicates
        /// (same price and same date) to avoid redundant data.
        /// </summary>
        public bool ShouldSavePrice(decimal newPrice, DateTime date, List<CryptoPriceHistory> history)
        {
            if (newPrice <= 0) return false;
            return !history.Any(h => h.Date.Date == date.Date && h.Price == newPrice);
        }
    }
}