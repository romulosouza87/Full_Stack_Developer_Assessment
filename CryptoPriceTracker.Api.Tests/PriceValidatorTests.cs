using CryptoPriceTracker.Api.Models;
using CryptoPriceTracker.Api.Validators;
using Xunit;

namespace CryptoPriceTracker.Api.Tests
{
    public class PriceValidatorTests
    {
        private readonly PriceValidator _validator;

        public PriceValidatorTests()
        {
            _validator = new PriceValidator();
        }

        [Fact]
        public void ShouldSavePrice_ValidPrice_ReturnsTrue()
        {
            // Arrange
            var newPrice = 50000m;
            var date = DateTime.UtcNow;
            var history = new List<CryptoPriceHistory>();

            // Act
            var result = _validator.ShouldSavePrice(newPrice, date, history);

            // Assert
            Assert.True(result);
        }

        [Fact]
        public void ShouldSavePrice_ZeroPrice_ReturnsFalse()
        {
            // Arrange
            var newPrice = 0m;
            var date = DateTime.UtcNow;
            var history = new List<CryptoPriceHistory>();

            // Act
            var result = _validator.ShouldSavePrice(newPrice, date, history);

            // Assert
            Assert.False(result);
        }

        [Fact]
        public void ShouldSavePrice_NegativePrice_ReturnsFalse()
        {
            // Arrange
            var newPrice = -100m;
            var date = DateTime.UtcNow;
            var history = new List<CryptoPriceHistory>();

            // Act
            var result = _validator.ShouldSavePrice(newPrice, date, history);

            // Assert
            Assert.False(result);
        }

        [Fact]
        public void ShouldSavePrice_DuplicatePriceSameDate_ReturnsFalse()
        {
            // Arrange
            var newPrice = 50000m;
            var date = DateTime.UtcNow.Date;
            var history = new List<CryptoPriceHistory>
            {
                new CryptoPriceHistory
                {
                    Id = 1,
                    Price = 50000m,
                    Date = date
                }
            };

            // Act
            var result = _validator.ShouldSavePrice(newPrice, date, history);

            // Assert
            Assert.False(result);
        }

        [Fact]
        public void ShouldSavePrice_DifferentPriceSameDate_ReturnsTrue()
        {
            // Arrange
            var newPrice = 51000m;
            var date = DateTime.UtcNow.Date;
            var history = new List<CryptoPriceHistory>
            {
                new CryptoPriceHistory
                {
                    Id = 1,
                    Price = 50000m,
                    Date = date
                }
            };

            // Act
            var result = _validator.ShouldSavePrice(newPrice, date, history);

            // Assert
            Assert.True(result);
        }

        [Fact]
        public void ShouldSavePrice_SamePriceDifferentDate_ReturnsTrue()
        {
            // Arrange
            var newPrice = 50000m;
            var date = DateTime.UtcNow.Date;
            var history = new List<CryptoPriceHistory>
            {
                new CryptoPriceHistory
                {
                    Id = 1,
                    Price = 50000m,
                    Date = date.AddDays(-1)
                }
            };

            // Act
            var result = _validator.ShouldSavePrice(newPrice, date, history);

            // Assert
            Assert.True(result);
        }
    }
}
