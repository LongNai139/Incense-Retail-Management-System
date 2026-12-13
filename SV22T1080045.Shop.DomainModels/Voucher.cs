using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SV22T1080045.Shop.DomainModels
{
    public enum VoucherType { Percent = 1, FixedAmount = 2 }

    public class Voucher : _BaseEntity
    {
        public string Code { get; set; } = "";
        public string Description { get; set; } = "";
        public VoucherType DiscountType { get; set; } = VoucherType.Percent;

        /// <summary>Giá trị giảm: % hoặc số tiền cố định (VND)</summary>
        public decimal DiscountValue { get; set; }

        /// <summary>Giảm tối đa bao nhiêu (áp dụng khi DiscountType = Percent)</summary>
        public decimal? MaxDiscount { get; set; }

        /// <summary>Đơn hàng tối thiểu để áp dụng</summary>
        public decimal MinOrderAmount { get; set; } = 0;

        public DateTime? ExpiresAt { get; set; }
        public int? MaxUsage { get; set; }
        public int UsedCount { get; set; } = 0;
        public bool IsActive { get; set; } = true;

        public bool IsValid(decimal orderAmount)
        {
            if (!IsActive) return false;
            if (DiscountValue <= 0) return false;
            // ExpiresAt lưu ngày cuối cùng được dùng (00:00) → còn hiệu lực hết ngày đó
            if (ExpiresAt.HasValue && ExpiresAt.Value < DateTime.Today) return false;
            if (MaxUsage.HasValue && UsedCount >= MaxUsage.Value) return false;
            if (orderAmount < MinOrderAmount) return false;
            return true;
        }

        public decimal Calculate(decimal orderAmount)
        {
            if (DiscountValue <= 0 || orderAmount <= 0)
                return 0m;

            decimal discount;
            if (DiscountType == VoucherType.Percent)
            {
                // Phần trăm tối đa 100% — voucher cấu hình sai không được giảm vượt đơn
                var percent = Math.Min(DiscountValue, 100m);
                discount = orderAmount * percent / 100;
                if (MaxDiscount.HasValue)
                    discount = Math.Min(discount, MaxDiscount.Value);
            }
            else
            {
                discount = DiscountValue;
            }

            // VND nguyên: phiếu thu/công nợ chỉ nhận số nguyên — giảm giá lẻ
            // sẽ để FinalAmount lẻ và khoản dư không thể tất toán.
            discount = Math.Round(discount, 0, MidpointRounding.AwayFromZero);
            // MaxDiscount lẻ (dữ liệu cũ): kết quả nguyên không được vượt trần gốc —
            // trần hiệu lực là phần nguyên của MaxDiscount.
            if (DiscountType == VoucherType.Percent && MaxDiscount.HasValue)
                discount = Math.Min(discount, decimal.Truncate(MaxDiscount.Value));
            return Math.Clamp(discount, 0m, orderAmount);
        }
    }
}
