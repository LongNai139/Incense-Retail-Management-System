namespace SV22T1080045.Shop.Abstractions.Models.Warehouse
{
    /// <summary>Phân bổ thủ công một khoản nợ trong phiếu thu</summary>
    public class ReceiptAllocationInput
    {
        public int DebtId { get; set; }
        public decimal Amount { get; set; }
    }

    /// <summary>
    /// Input tạo phiếu thu khách hàng (G2.1).
    /// AllocationMode: "Fifo" (tự động, cũ nhất trước) hoặc "Manual" (Allocations bắt buộc).
    /// RequestKey: idempotency key cấp request do client sinh.
    /// </summary>
    public class CreatePaymentReceiptRequest
    {
        public const string ModeFifo = "Fifo";
        public const string ModeManual = "Manual";

        public int CustomerId { get; set; }
        public decimal TotalAmount { get; set; }
        public string PaymentMethod { get; set; } = string.Empty;
        public string? Reference { get; set; }
        public string? Description { get; set; }
        public string AllocationMode { get; set; } = ModeFifo;
        public List<ReceiptAllocationInput>? Allocations { get; set; }
        public string RequestKey { get; set; } = string.Empty;
    }

    /// <summary>
    /// Input dùng số dư tín dụng khách hàng thanh toán công nợ (G2.2).
    /// AllocationMode: "Fifo" hoặc "Manual" (Allocations bắt buộc).
    /// RequestKey: idempotency key cấp request do client sinh.
    /// </summary>
    public class ApplyCustomerCreditRequest
    {
        public const string ModeFifo = CreatePaymentReceiptRequest.ModeFifo;
        public const string ModeManual = CreatePaymentReceiptRequest.ModeManual;

        public int CustomerId { get; set; }
        public decimal Amount { get; set; }
        public string AllocationMode { get; set; } = ModeFifo;
        public List<ReceiptAllocationInput>? Allocations { get; set; }
        public string RequestKey { get; set; } = string.Empty;
    }

    /// <summary>
    /// Input hủy phiếu thu (G2.3) — đảo bút toán, không xóa lịch sử.
    /// RequestKey: idempotency key cấp request do client sinh.
    /// </summary>
    public class VoidPaymentReceiptRequest
    {
        public int ReceiptId { get; set; }
        public string Reason { get; set; } = string.Empty;
        public string RequestKey { get; set; } = string.Empty;
    }

    /// <summary>Số dư tín dụng của khách: cache vs ledger đối chiếu</summary>
    public class CustomerCreditInfo
    {
        public int CustomerId { get; set; }
        public bool HasAccount { get; set; }
        public decimal Balance { get; set; }
        public decimal LedgerBalance { get; set; }
        public bool IsConsistent => Balance == LedgerBalance;
    }

    /// <summary>Account tín dụng có cache lệch ledger — cần đối soát</summary>
    public class CustomerCreditMismatch
    {
        public int AccountId { get; set; }
        public int CustomerId { get; set; }
        public decimal Balance { get; set; }
        public decimal LedgerBalance { get; set; }
    }
}
