using SV22T1080045.Shop.DomainModels.Warehouse;

namespace SV22T1080045.Shop.Tests.Warehouse
{
    /// <summary>
    /// Test cho các quy tắc thuần mới: khoảng ngày báo cáo, bucket tuổi nợ,
    /// ghi chú giải quyết ngoại lệ và nhãn tiếng Việt.
    /// </summary>
    public class DebtDomainRulesTests
    {
        // ---------- DebtReportRules.IsValidDateRange ----------

        [Fact]
        public void IsValidDateRange_MissingEitherSide_IsValid()
        {
            Assert.True(DebtReportRules.IsValidDateRange(null, DateTime.Today));
            Assert.True(DebtReportRules.IsValidDateRange(DateTime.Today, null));
            Assert.True(DebtReportRules.IsValidDateRange(null, null));
        }

        [Fact]
        public void IsValidDateRange_StartAfterEnd_IsInvalid()
        {
            Assert.False(DebtReportRules.IsValidDateRange(
                new DateTime(2026, 2, 10), new DateTime(2026, 2, 1)));
        }

        [Fact]
        public void IsValidDateRange_EqualDatesAndTimeIgnored_IsValid()
        {
            // Cùng ngày nhưng start mang giờ muộn hơn vẫn hợp lệ (so theo ngày)
            Assert.True(DebtReportRules.IsValidDateRange(
                new DateTime(2026, 2, 1, 23, 59, 0), new DateTime(2026, 2, 1, 0, 0, 0)));
        }

        // ---------- DebtReportRules.AgingBucketIndex ----------

        [Fact]
        public void AgingBucketIndex_NotYetDue_IsBucket0()
        {
            var asOf = new DateTime(2026, 3, 10);
            Assert.Equal(0, DebtReportRules.AgingBucketIndex(asOf, asOf.Date));
            Assert.Equal(0, DebtReportRules.AgingBucketIndex(asOf, asOf.Date.AddDays(5)));
        }

        [Fact]
        public void AgingBucketIndex_Boundaries()
        {
            var asOf = new DateTime(2026, 3, 10, 15, 30, 0); // có giờ — phải bỏ qua
            Assert.Equal(1, DebtReportRules.AgingBucketIndex(asOf, asOf.Date.AddDays(-1)));
            Assert.Equal(1, DebtReportRules.AgingBucketIndex(asOf, asOf.Date.AddDays(-30)));
            Assert.Equal(2, DebtReportRules.AgingBucketIndex(asOf, asOf.Date.AddDays(-31)));
            Assert.Equal(2, DebtReportRules.AgingBucketIndex(asOf, asOf.Date.AddDays(-60)));
            Assert.Equal(3, DebtReportRules.AgingBucketIndex(asOf, asOf.Date.AddDays(-61)));
        }

        // ---------- DebtException.IsValidResolutionNote ----------

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("ngắn")]
        public void IsValidResolutionNote_InvalidNotes_ReturnFalse(string? notes)
        {
            Assert.False(DebtException.IsValidResolutionNote(notes));
        }

        [Theory]
        [InlineData("1234567890")]
        [InlineData("  đã gọi khách xác nhận  ")]
        public void IsValidResolutionNote_ValidNotes_ReturnTrue(string notes)
        {
            Assert.True(DebtException.IsValidResolutionNote(notes));
        }

        // ---------- DebtExceptionLabels ----------

        [Theory]
        [InlineData("FINAL_AMOUNT_ZERO", "FinalAmount = 0")]
        [InlineData("FINAL_AMOUNT_NEGATIVE", "FinalAmount âm")]
        [InlineData("PAYMENT_DATA_INVALID", "Dữ liệu thanh toán lỗi")]
        [InlineData("RECONCILIATION_MISMATCH", "Đối soát không khớp")]
        public void TypeLabel_KnownCodes_ReturnVietnamese(string code, string expected)
        {
            Assert.Equal(expected, DebtExceptionLabels.TypeLabel(code));
        }

        [Fact]
        public void TypeLabel_UnknownCode_ReturnsRaw()
        {
            Assert.Equal("OTHER_CODE", DebtExceptionLabels.TypeLabel("OTHER_CODE"));
        }

        [Theory]
        [InlineData("Pending", "Chờ xử lý")]
        [InlineData("Reviewed", "Đã xem xét")]
        [InlineData("Resolved", "Đã giải quyết")]
        public void StatusLabel_KnownStatuses_ReturnVietnamese(string status, string expected)
        {
            Assert.Equal(expected, DebtExceptionLabels.StatusLabel(status));
        }

        // ---------- CustomerDebt.EffectiveStatus ----------

        [Fact]
        public void EffectiveStatus_OverdueRemaining_OverridesStoredStatus()
        {
            var debt = new CustomerDebt
            {
                DebtAmount = 100_000m,
                PaidAmount = 40_000m,
                DueDate = DateTime.Today.AddDays(-1),
                Status = "PartiallyPaid"
            };

            Assert.True(debt.IsOverdue);
            Assert.Equal("Overdue", debt.EffectiveStatus);
        }

        [Fact]
        public void EffectiveStatus_PaidInFull_KeepsStoredStatus()
        {
            var debt = new CustomerDebt
            {
                DebtAmount = 100_000m,
                PaidAmount = 100_000m,
                DueDate = DateTime.Today.AddDays(-10),
                Status = "Paid"
            };

            Assert.False(debt.IsOverdue);
            Assert.Equal("Paid", debt.EffectiveStatus);
        }

        [Fact]
        public void EffectiveStatus_DueToday_NotOverdue()
        {
            var debt = new CustomerDebt
            {
                DebtAmount = 100_000m,
                PaidAmount = 0m,
                DueDate = DateTime.Today,
                Status = "Pending"
            };

            Assert.False(debt.IsOverdue);
            Assert.Equal("Pending", debt.EffectiveStatus);
        }
    }
}
