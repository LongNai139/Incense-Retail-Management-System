using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.Tests.DomainModels
{
    public class VoucherTests
    {
        private static Voucher ValidVoucher() => new()
        {
            Code = "TEST10",
            DiscountType = VoucherType.Percent,
            DiscountValue = 10,
            IsActive = true,
            UsedCount = 0
        };

        [Fact]
        public void IsValid_ExpiresAtToday_StillValid()
        {
            var voucher = ValidVoucher();
            voucher.ExpiresAt = DateTime.Today; // 00:00 hôm nay — ngày cuối được dùng

            Assert.True(voucher.IsValid(100_000));
        }

        [Fact]
        public void IsValid_ExpiresAtYesterday_Invalid()
        {
            var voucher = ValidVoucher();
            voucher.ExpiresAt = DateTime.Today.AddDays(-1);

            Assert.False(voucher.IsValid(100_000));
        }

        [Fact]
        public void IsValid_ExpiresAtTomorrow_Valid()
        {
            var voucher = ValidVoucher();
            voucher.ExpiresAt = DateTime.Today.AddDays(1);

            Assert.True(voucher.IsValid(100_000));
        }

        [Fact]
        public void IsValid_NoExpiry_Valid()
        {
            var voucher = ValidVoucher();
            voucher.ExpiresAt = null;

            Assert.True(voucher.IsValid(100_000));
        }

        [Fact]
        public void IsValid_UsageLimitReached_Invalid()
        {
            var voucher = ValidVoucher();
            voucher.MaxUsage = 5;
            voucher.UsedCount = 5;

            Assert.False(voucher.IsValid(100_000));
        }

        [Fact]
        public void IsValid_BelowMinOrder_Invalid()
        {
            var voucher = ValidVoucher();
            voucher.MinOrderAmount = 500_000;

            Assert.False(voucher.IsValid(100_000));
            Assert.True(voucher.IsValid(500_000));
        }

        [Fact]
        public void Calculate_Percent_CapsAtOrderAmount()
        {
            var voucher = ValidVoucher();
            voucher.DiscountValue = 150; // >100% bị clamp về 100%

            Assert.Equal(100_000m, voucher.Calculate(100_000));
        }

        [Fact]
        public void Calculate_FixedAmount_ClampedToOrderAmount()
        {
            var voucher = ValidVoucher();
            voucher.DiscountType = VoucherType.FixedAmount;
            voucher.DiscountValue = 200_000;

            Assert.Equal(100_000m, voucher.Calculate(100_000));
        }
    }
}
