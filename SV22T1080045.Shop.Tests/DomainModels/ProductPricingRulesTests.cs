using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.Tests.DomainModels
{
    public class ProductPricingRulesTests
    {
        [Fact]
        public void CalculatePriceAfterDiscount_NormalPercent()
        {
            // 100.000 * (100 - 10) / 100 = 90.000
            Assert.Equal(90_000m, ProductPricingRules.CalculatePriceAfterDiscount(100_000m, 10m));
        }

        [Fact]
        public void CalculatePriceAfterDiscount_ZeroDiscount_ReturnsListPrice()
        {
            Assert.Equal(100_000m, ProductPricingRules.CalculatePriceAfterDiscount(100_000m, 0m));
        }

        [Fact]
        public void CalculatePriceAfterDiscount_ZeroListPrice_ReturnsZero()
        {
            Assert.Equal(0m, ProductPricingRules.CalculatePriceAfterDiscount(0m, 10m));
        }

        [Fact]
        public void GetCustomerPrice_PrefersDiscountPercent()
        {
            Assert.Equal(80_000m,
                ProductPricingRules.GetCustomerPrice(100_000m, 0m, 20m, 0m));
        }

        [Fact]
        public void GetCustomerPrice_FallsBackToPriceAfterDiscount()
        {
            Assert.Equal(75_000m,
                ProductPricingRules.GetCustomerPrice(100_000m, 0m, 0m, 75_000m));
        }

        [Fact]
        public void GetCustomerPrice_PriceAfterDiscountAboveListPrice_Ignored()
        {
            Assert.Equal(100_000m,
                ProductPricingRules.GetCustomerPrice(100_000m, 0m, 0m, 120_000m));
        }
    }
}
