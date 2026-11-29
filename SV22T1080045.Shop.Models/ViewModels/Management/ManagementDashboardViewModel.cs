using SV22T1080045.Shop.Models.ViewModels.Product;
using System.ComponentModel.DataAnnotations;

namespace SV22T1080045.Shop.Models.ViewModels.Management
{
    public class ManagementDashboardViewModel
    {
        public List<ManagementCategoryOptionViewModel> Categories { get; set; } = new();
        public List<ManagementUnitOptionViewModel> Units { get; set; } = new();
        public List<ManagementProductRowViewModel> AllProducts { get; set; } = new();
        public List<ManagementProductRowViewModel> BestSellerProducts { get; set; } = new();
        public List<ManagementProductRowViewModel> LowStockProducts { get; set; } = new();
        public int OutOfStockCount { get; set; }
        public List<CategorySalesSummaryViewModel> CategorySales { get; set; } = new();
        public decimal CategorySalesTotalRevenue { get; set; }
        public RevenuePointViewModel? BestRevenuePoint { get; set; }
        public List<ManagementProductRowViewModel> Products { get; set; } = new();
        public ProductEditViewModel ProductForm { get; set; } = new();

        public string SearchValue { get; set; } = "";
        public int? CategoryId { get; set; }
        public string ProductStatus { get; set; } = "";
        public int ProductPage { get; set; } = 1;
        public int ProductPageSize { get; set; } = 10;
        public int ProductTotalCount { get; set; }
        public int ProductTotalPages { get; set; } = 1;
        public int? LastSavedProductId { get; set; }
        public string? LastSavedAction { get; set; }

        public string RevenuePeriod { get; set; } = "day";
        public DateTime RevenueDate { get; set; } = DateTime.Today;
        public DateTime RevenueRangeStart { get; set; } = DateTime.Today;
        public DateTime RevenueRangeEnd { get; set; } = DateTime.Today.AddDays(1);
        public ManagementMetricSummary RevenueSummary { get; set; } = new();
        public List<RevenuePointViewModel> RevenuePoints { get; set; } = new();

        // Trạng thái bộ chọn kỳ Năm → Quý → Tháng → Ngày (_PeriodSwitcher).
        // RevenueRangeStart/End là khoảng ngày thực tế đã truy vấn (end loại trừ).
        public string PeriodView { get; set; } = "year";
        public int PeriodYear { get; set; } = DateTime.Today.Year;
        public int? PeriodQuarter { get; set; }
        public int? PeriodMonth { get; set; }
        public int? PeriodDay { get; set; }
        public List<int> RevenueYears { get; set; } = new();
        /// <summary>Sổ doanh thu–thu tiền theo ngày (mẫu sheet "Công ty" trong Excel) cho kỳ đang chọn.</summary>
        public List<RevenueLedgerRowViewModel> RevenueLedger { get; set; } = new();
        /// <summary>Dòng phân cấp (header tháng/quý + ngày + ghi chú) cho bảng sổ.</summary>
        public List<RevenueLedgerEntryViewModel> RevenueLedgerEntries { get; set; } = new();
        /// <summary>Được nhập ghi chú thủ công trên sổ doanh thu (quyền manage_daily_note).</summary>
        public bool CanManageDailyNotes { get; set; }

        public List<ManagementOrderViewModel> RecentOrders { get; set; } = new();
        public List<OrderStatusGroupViewModel> OrderStatusGroups { get; set; } = new();
        /// <summary>Tổng đơn đang Chờ xử lý + Đang chuẩn bị (đếm thật, không giới hạn 10 đơn gần nhất).</summary>
        public int PendingOrderCount { get; set; }
        /// <summary>Số đơn mới tạo hôm nay (theo OrderDate, giờ VN).</summary>
        public int NewOrdersTodayCount { get; set; }

        public List<CustomerManagementRowViewModel> Customers { get; set; } = new();
        public CustomerManagementRowViewModel? SelectedCustomer { get; set; }
        public List<CustomerPurchaseHistoryViewModel> SelectedCustomerHistory { get; set; } = new();
        public bool ShowFullCustomerHistory { get; set; }

        public ManagementVoucherInput VoucherForm { get; set; } = new();
        public List<ManagementVoucherViewModel> Vouchers { get; set; } = new();
        public string? VoucherMessage { get; set; }

        public string ReportPeriod { get; set; } = "month";
        public DateTime ReportDate { get; set; } = DateTime.Today;
        public DateTime ReportRangeStart { get; set; } = DateTime.Today;
        public DateTime ReportRangeEnd { get; set; } = DateTime.Today.AddDays(1);
        public ManagementMetricSummary ReportSummary { get; set; } = new();
        public List<RevenuePointViewModel> ReportRevenuePoints { get; set; } = new();
        public List<ProductSalesReportViewModel> ProductSalesReports { get; set; } = new();
        public List<CustomerManagementRowViewModel> TopCustomers { get; set; } = new();
    }

    public class ManagementCategoryOptionViewModel
    {
        public int Id { get; set; }
        public string CategoryName { get; set; } = "";
    }

    public class CategorySalesSummaryViewModel
    {
        public int CategoryId { get; set; }
        public string CategoryName { get; set; } = "";
        public int Quantity { get; set; }
        public decimal Revenue { get; set; }
        public decimal RevenueShare { get; set; }
        public string Color { get; set; } = "#c9a961";
    }

    public class ManagementUnitOptionViewModel
    {
        public int Id { get; set; }
        public string UnitName { get; set; } = "";
    }

    public class ManagementProductRowViewModel
    {
        public int Id { get; set; }
        public string ProductName { get; set; } = "";
        public int UnitId { get; set; }
        public int CategoryId { get; set; }
        public decimal ImportPrice { get; set; }
        public decimal SalePrice { get; set; }
        public decimal DiscountPercent { get; set; }
        public decimal PriceAfterDiscount { get; set; }
        public string? Origin { get; set; }
        public string? OilContent { get; set; }
        public int? Quantity { get; set; }
        public int LowStockThreshold { get; set; } = 5;
        public int? SoldCount { get; set; }
        public string? ImageUrl { get; set; }
    }

    public class ManagementMetricSummary
    {
        public decimal Revenue { get; set; }
        public decimal TotalRevenue { get; set; } // Tổng doanh thu mọi thời gian
        public decimal PreviousRevenue { get; set; }
        public int OrderCount { get; set; }
        public int CompletedOrderCount { get; set; }
        public int NewCustomerCount { get; set; }
        public int GuestOrderCount { get; set; }
        /// <summary>Số đơn và doanh thu của đối tác (PartnerId IS NOT NULL) trong kỳ.</summary>
        public int PartnerOrderCount { get; set; }
        public decimal PartnerRevenue { get; set; }
        public decimal AverageOrderValue => OrderCount == 0 ? 0 : Revenue / OrderCount;
        public decimal RevenueChangePercent => PreviousRevenue == 0
            ? (Revenue > 0 ? 100 : 0)
            : (Revenue - PreviousRevenue) / PreviousRevenue * 100;
    }

    public class RevenuePointViewModel
    {
        public string Label { get; set; } = "";
        public decimal Revenue { get; set; }
        /// <summary>Doanh thu cùng khung giờ hôm qua (chỉ điền trên trang vận hành); null = chưa tới giờ đó.</summary>
        public decimal? CompareRevenue { get; set; }
        public int OrderCount { get; set; }
        public decimal PercentOfMax { get; set; }
    }

    /// <summary>Một dòng sổ doanh thu–thu tiền theo ngày trên trang Tổng quan.</summary>
    public class RevenueLedgerRowViewModel
    {
        public DateTime Date { get; set; }
        public int OrderCount { get; set; }
        public decimal Revenue { get; set; }
        public decimal Collected { get; set; }
        public decimal OpeningBalance { get; set; }
        public decimal ClosingBalance { get; set; }
        public string Explanation { get; set; } = "";
    }

    /// <summary>Một dòng trong sổ phân cấp: ngày, hoặc tổng tháng/quý (header tô đậm).</summary>
    public class RevenueLedgerEntryViewModel
    {
        /// <summary>0 = ngày, 1 = tổng tháng, 2 = tổng quý (RevenueLedgerEntryKinds).</summary>
        public int Kind { get; set; }
        /// <summary>Kiểu tô màu dòng ngày (RevenueLedgerDayStyles); chỉ áp dụng Kind=0.</summary>
        public int DayStyle { get; set; }
        public DateTime Date { get; set; }
        public string Label { get; set; } = "";
        public int OrderCount { get; set; }
        public decimal Revenue { get; set; }
        public decimal Collected { get; set; }
        public decimal OpeningBalance { get; set; }
        public decimal ClosingBalance { get; set; }
        public string? Note { get; set; }
        /// <summary>Ghi chú gộp từ các đơn trong ngày.</summary>
        public string? OrderNotes { get; set; }
        public string Explanation { get; set; } = "";
    }

    public class ManagementOrderViewModel
    {
        public int Id { get; set; }
        public string OrderCode => $"#TH{Id:D6}";
        public DateTime OrderDate { get; set; }
        public decimal TotalAmount { get; set; }
        public int Status { get; set; }
        public string CustomerName { get; set; } = "";
        public string CustomerPhone { get; set; } = "";
        public string CustomerEmail { get; set; } = "";
        public string ShippingAddress { get; set; } = "";
        public int ItemCount { get; set; }
        public int ProductTypeCount { get; set; }
        public bool IsGuest { get; set; }
    }

    public class OrderStatusGroupViewModel
    {
        public int Status { get; set; }
        public string StatusText { get; set; } = "";
        public string StatusClass { get; set; } = "";
        public List<ManagementOrderViewModel> Orders { get; set; } = new();
    }

    public class ManagementOrderDetailViewModel
    {
        public int Id { get; set; }
        public string ProductName { get; set; } = "";
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal LineTotal => Quantity * UnitPrice;
    }

    public class CustomerManagementRowViewModel
    {
        public int Id { get; set; }
        /// <summary>OrderCustomerTypes: Guest / Customer / Partner — chỉ set từ báo cáo doanh thu.</summary>
        public int CustomerType { get; set; }
        public string CustomerName { get; set; } = "";
        public string Phone { get; set; } = "";
        public string? Email { get; set; }
        public string? Address { get; set; }
        public string Role { get; set; } = "Customer";
        public DateTime CreatedTime { get; set; }
        public int OrderCount { get; set; }
        public decimal TotalSpent { get; set; }
        public DateTime? LastOrderDate { get; set; }
    }

    public class CustomerPurchaseHistoryViewModel
    {
        public int OrderId { get; set; }
        public string OrderCode => $"#TH{OrderId:D6}";
        public DateTime OrderDate { get; set; }
        public decimal TotalAmount { get; set; }
        public int Status { get; set; }
        public int ItemCount { get; set; }
        public List<string> ProductNames { get; set; } = new();
    }

    public class ProductSalesReportViewModel
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; } = "";
        public int Quantity { get; set; }
        /// <summary>Giá trị dòng hàng trước giảm giá — không phải doanh thu ghi nhận.</summary>
        public decimal LineValue { get; set; }
        public int OrderCount { get; set; }
    }

    public enum ManagementVoucherDiscountType
    {
        Percent = 1,
        FixedAmount = 2
    }

    public class ManagementVoucherViewModel
    {
        public int Id { get; set; }
        public string Code { get; set; } = "";
        public ManagementVoucherDiscountType DiscountType { get; set; } = ManagementVoucherDiscountType.Percent;
        public decimal DiscountValue { get; set; }
        public decimal MinOrderAmount { get; set; }
        public string Description { get; set; } = "";
        public int? MaxUsage { get; set; }
        public int UsedCount { get; set; }
        public bool IsActive { get; set; }
        public DateTime? ExpiresAt { get; set; }
    }

    public class ManagementVoucherInput
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập mã giảm giá.")]
        public string Code { get; set; } = "";

        public string Description { get; set; } = "";
        public ManagementVoucherDiscountType DiscountType { get; set; } = ManagementVoucherDiscountType.Percent;

        [Range(0.01, double.MaxValue, ErrorMessage = "Giá trị giảm phải lớn hơn 0.")]
        public decimal DiscountValue { get; set; } = 10;

        public decimal? MaxDiscount { get; set; }
        public decimal MinOrderAmount { get; set; }
        public DateTime? ExpiresAt { get; set; }
        public int? MaxUsage { get; set; }
        public bool IsActive { get; set; } = true;
    }

    public class ProductManagementDetailViewModel
    {
        public ProductEditViewModel Product { get; set; } = new();
        public List<ManagementCategoryOptionViewModel> Categories { get; set; } = new();
        public List<ManagementUnitOptionViewModel> Units { get; set; } = new();
    }
}
