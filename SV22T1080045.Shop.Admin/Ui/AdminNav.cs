using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.Admin.Ui
{
    /// <summary>
    /// Một mục menu trong sidebar khu quản trị.
    /// Khai báo một chỗ tại <see cref="AdminNav"/>, layout render bằng vòng lặp.
    /// </summary>
    public sealed class AdminNavItem
    {
        public required string Text { get; init; }
        public required string Controller { get; init; }
        public required string Action { get; init; }

        /// <summary>Mã phòng ban được thấy mục này; null = dùng danh sách của nhóm.</summary>
        public string[]? Departments { get; init; }

        /// <summary>Quyền hiển thị — mục hiện khi user có ÍT NHẤT MỘT quyền trong danh sách.</summary>
        public required string[] Permissions { get; init; }

        /// <summary>Quyền bắt buộc thêm (AND) ngoài <see cref="Permissions"/>, nếu có.</summary>
        public string[]? PermissionsAnd { get; init; }

        /// <summary>Controller khác cũng tô sáng mục này (bất kể action).</summary>
        public string[]? ActiveControllers { get; init; }

        /// <summary>Action khác của cùng <see cref="Controller"/> cũng tô sáng mục này.</summary>
        public string[]? ActiveActions { get; init; }
    }

    public sealed class AdminNavGroup
    {
        public required string Text { get; init; }
        public required string Icon { get; init; }
        /// <summary>Mã phòng ban được thấy nhóm này.</summary>
        public required string[] Departments { get; init; }
        public required List<AdminNavItem> Items { get; init; }
    }

    /// <summary>
    /// Cây menu sidebar khu quản trị — nguồn dữ liệu duy nhất (đặc tả sidebar-spec.md mục 3).
    /// Đổi phòng ban của nhóm/mục chỉ cần sửa mảng mã phòng ban ở đây.
    /// </summary>
    public static class AdminNav
    {
        private static readonly string[] MgmtBusiness = { DepartmentCodes.Management, DepartmentCodes.Business };
        private static readonly string[] MgmtWarehouse = { DepartmentCodes.Management, DepartmentCodes.Warehouse };
        private static readonly string[] MgmtFinance = { DepartmentCodes.Management, DepartmentCodes.Finance };
        private static readonly string[] MgmtHr = { DepartmentCodes.Management, DepartmentCodes.HR };
        private static readonly string[] MgmtOnly = { DepartmentCodes.Management };

        // Tái dùng đúng bộ điều kiện quyền đang dùng trong _AdminLayout cũ.
        private static readonly string[] CatalogPerms =
            { PermissionConstants.ManageCategory, PermissionConstants.ManageUnit, PermissionConstants.ManageSystem };
        private static readonly string[] PartnerPerms =
            { PermissionConstants.ViewPartner, PermissionConstants.ManagePartner, PermissionConstants.ManagePartnerPrice, PermissionConstants.ManageSystem };
        private static readonly string[] RevenuePerms =
            { PermissionConstants.ViewReport, PermissionConstants.ViewRevenue };
        private static readonly string[] ReportPerms = { PermissionConstants.ViewReport };
        private static readonly string[] PartnerReportPerms =
            { PermissionConstants.ViewPartnerReport, PermissionConstants.ManageSystem };
        private static readonly string[] SettingsPerms =
            { PermissionConstants.ManagePermission, PermissionConstants.ManageSystem };

        public static readonly List<AdminNavGroup> Groups = new()
        {
            new AdminNavGroup
            {
                Text = "Bán hàng", Icon = "shopping-bag", Departments = MgmtBusiness,
                Items = new List<AdminNavItem>
                {
                    new() { Text = "Đơn hàng", Controller = "Management", Action = "Orders", Permissions = new[] { PermissionConstants.ViewOrder } },
                    new() { Text = "Đơn legacy", Controller = "LegacyOrders", Action = "Index", Permissions = new[] { PermissionConstants.ViewOrder } },
                    new() { Text = "Khách hàng", Controller = "Management", Action = "Customers", Permissions = new[] { PermissionConstants.ViewCustomer } },
                    new() { Text = "Mã giảm giá", Controller = "Management", Action = "Discounts", Permissions = new[] { PermissionConstants.ManageVoucher } },
                }
            },
            new AdminNavGroup
            {
                Text = "Kho & sản phẩm", Icon = "package", Departments = MgmtWarehouse,
                Items = new List<AdminNavItem>
                {
                    new()
                    {
                        Text = "Tổng quan kho", Controller = "Warehouse", Action = "Index",
                        Permissions = new[] { PermissionConstants.ViewInventory },
                        PermissionsAnd = new[] { PermissionConstants.ViewDebt }
                    },
                    new() { Text = "Giao dịch kho", Controller = "Warehouse", Action = "StockTransactions", Permissions = new[] { PermissionConstants.ViewInventory } },
                    new()
                    {
                        Text = "Sản phẩm", Controller = "Management", Action = "Products",
                        Permissions = new[] { PermissionConstants.ViewProduct },
                        ActiveControllers = new[] { "Product" },
                        ActiveActions = new[] { "ProductDetails" }
                    },
                    new() { Text = "Danh mục", Controller = "Catalog", Action = "Categories", Permissions = CatalogPerms },
                    new() { Text = "Đơn vị tính", Controller = "Catalog", Action = "Units", Permissions = CatalogPerms },
                }
            },
            new AdminNavGroup
            {
                Text = "Đối tác", Icon = "users", Departments = MgmtBusiness,
                Items = new List<AdminNavItem>
                {
                    new() { Text = "Danh sách đối tác", Controller = "Partner", Action = "Index", Permissions = PartnerPerms },
                    new() { Text = "Tạo đơn đối tác", Controller = "Partner", Action = "CreateOrder", Permissions = PartnerPerms },
                    new() { Text = "Bảng giá đối tác", Controller = "Partner", Action = "Prices", Permissions = PartnerPerms },
                    new() { Text = "Trả hàng", Controller = "PartnerReturn", Action = "Returns", Permissions = PartnerPerms, ActiveControllers = new[] { "PartnerReturn" } },
                    new() { Text = "Email đối tác", Controller = "PartnerEmail", Action = "Index", Permissions = PartnerPerms, ActiveControllers = new[] { "PartnerEmail" } },
                }
            },
            new AdminNavGroup
            {
                Text = "Công nợ đối tác", Icon = "credit-card", Departments = MgmtFinance,
                Items = new List<AdminNavItem>
                {
                    new() { Text = "Hóa đơn đối tác", Controller = "PartnerFinance", Action = "Invoices", Permissions = PartnerPerms },
                    new() { Text = "Công nợ đối tác", Controller = "PartnerFinance", Action = "Debt", Permissions = PartnerPerms },
                    new()
                    {
                        Text = "Phiếu thu", Controller = "PartnerFinance", Action = "Receipts",
                        Permissions = PartnerPerms,
                        ActiveActions = new[] { "ReceiptDetail", "CreateReceipt", "Allocate" }
                    },
                    new() { Text = "Ứng trước", Controller = "PartnerFinance", Action = "Advance", Permissions = PartnerPerms },
                    new() { Text = "Hoàn tiền", Controller = "PartnerRefund", Action = "Refunds", Permissions = PartnerPerms, ActiveControllers = new[] { "PartnerRefund" } },
                    new() { Text = "Đối soát NH", Controller = "PartnerBank", Action = "Index", Permissions = PartnerPerms, ActiveControllers = new[] { "PartnerBank" } },
                }
            },
            new AdminNavGroup
            {
                Text = "Báo cáo", Icon = "chart-column", Departments = MgmtFinance,
                Items = new List<AdminNavItem>
                {
                    new() { Text = "Doanh thu tổng hợp", Controller = "Management", Action = "RevenueDashboard", Permissions = RevenuePerms },
                    new() { Text = "Doanh thu giao hàng", Controller = "Management", Action = "RevenueHierarchy", Permissions = RevenuePerms },
                    new() { Text = "Báo cáo", Controller = "Management", Action = "Reports", Permissions = ReportPerms },
                    new() { Text = "Mục tiêu KPI", Controller = "Management", Action = "RevenueTargets", Permissions = ReportPerms },
                    new()
                    {
                        Text = "Báo cáo đối tác", Controller = "PartnerReport", Action = "Revenue",
                        Permissions = PartnerReportPerms, ActiveControllers = new[] { "PartnerReport" }
                    },
                }
            },
            new AdminNavGroup
            {
                Text = "Cài đặt", Icon = "settings", Departments = MgmtHr,
                Items = new List<AdminNavItem>
                {
                    new()
                    {
                        Text = "Phòng ban", Controller = "Department", Action = "Index",
                        Departments = MgmtHr, Permissions = SettingsPerms
                    },
                    new()
                    {
                        Text = "Hệ thống", Controller = "System", Action = "Index",
                        Departments = MgmtOnly, Permissions = SettingsPerms
                    },
                }
            },
        };
    }
}
