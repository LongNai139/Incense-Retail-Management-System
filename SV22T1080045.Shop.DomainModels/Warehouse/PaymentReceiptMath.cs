using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace SV22T1080045.Shop.DomainModels.Warehouse
{
    /// <summary>
    /// Phép tính thuần cho phiếu thu khách hàng — tách ra để unit test
    /// mà không cần DbContext (theo pattern CustomerDebtMath).
    /// </summary>
    public static class PaymentReceiptMath
    {
        /// <summary>
        /// FIFO: phân bổ tuần tự cho các khoản nợ theo CreatedTime tăng dần
        /// (cũ nhất trước, không ưu tiên quá hạn), cho phép trả một phần
        /// khoản cuối, không vượt số dư từng khoản và không vượt totalAmount.
        /// Trả về (DebtId, Amount) theo đúng thứ tự phân bổ.
        /// </summary>
        public static List<(int DebtId, decimal Amount)> PlanFifo(
            IEnumerable<CustomerDebt> debts,
            decimal totalAmount)
        {
            var plans = new List<(int DebtId, decimal Amount)>();
            var remaining = totalAmount;
            foreach (var debt in debts.OrderBy(d => d.CreatedTime).ThenBy(d => d.Id))
            {
                if (remaining <= 0) break;
                var open = debt.RemainingAmount;
                if (open <= 0) continue;
                var amount = Math.Min(open, remaining);
                plans.Add((debt.Id, amount));
                remaining -= amount;
            }
            return plans;
        }

        /// <summary>
        /// Fingerprint SHA256 của payload nghiệp vụ đã chuẩn hóa.
        /// Không gồm StaffId/thời điểm — cùng nghiệp vụ phải ra cùng fingerprint
        /// kể cả khi thứ tự allocations trong request khác nhau.
        /// </summary>
        public static string ComputeRequestFingerprint(
            int customerId,
            decimal totalAmount,
            string? paymentMethod,
            string? reference,
            string? description,
            string? allocationMode,
            IEnumerable<(int DebtId, decimal Amount)>? allocations)
        {
            var sb = new StringBuilder();
            sb.Append(customerId).Append('|')
              .Append(totalAmount.ToString(CultureInfo.InvariantCulture)).Append('|')
              .Append(paymentMethod?.Trim()).Append('|')
              .Append(reference?.Trim() ?? string.Empty).Append('|')
              .Append(description?.Trim() ?? string.Empty).Append('|')
              .Append(allocationMode?.Trim());
            if (allocations != null)
                foreach (var a in allocations.OrderBy(a => a.DebtId).ThenBy(a => a.Amount))
                    sb.Append('|').Append(a.DebtId).Append(':')
                      .Append(a.Amount.ToString(CultureInfo.InvariantCulture));
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString())))
                .ToLowerInvariant();
        }
    }
}
