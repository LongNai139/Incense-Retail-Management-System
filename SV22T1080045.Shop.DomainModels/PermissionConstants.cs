namespace SV22T1080045.Shop.DomainModels
{
    /// <summary>
    /// Định nghĩa các permission granular cho hệ thống
    /// Permission được đặt tên theo cấu trúc: action_resource
    /// Ví dụ: view_order, add_order, delete_order
    /// </summary>
    public static class PermissionConstants
    {
        // === QUẢN LÝ HỆ THỐNG (SYSTEM) ===
        public const string ManageSystem = "manage_system";          // Toàn quyền hệ thống (super admin)
        public const string ManagePermission = "manage_permission";  // Quản lý quyền (role, group)
        public const string ViewUser = "view_user";                  // Xem danh sách user
        public const string CreateUser = "create_user";              // Tạo user mới
        public const string EditUser = "edit_user";                  // Sửa user
        public const string DeleteUser = "delete_user";              // Xóa user
        public const string ResetPassword = "reset_password";        // Reset mật khẩu user
        public const string ViewLogs = "view_logs";                  // Xem logs hoạt động

        // === QUẢN LÝ ĐƠN HÀNG (ORDERS) ===
        public const string ViewOrder = "view_order";                // Xem danh sách đơn hàng
        public const string ViewOrderDetails = "view_order_details";  // Xem chi tiết đơn hàng
        public const string AddOrder = "add_order";                  // Tạo đơn hàng mới
        public const string EditOrder = "edit_order";                 // Sửa đơn hàng
        public const string DeleteOrder = "delete_order";            // Xóa đơn hàng
        public const string ApproveOrder = "approve_order";          // Duyệt/Xác nhận đơn hàng
        public const string CancelOrder = "cancel_order";            // Hủy đơn hàng
        public const string UpdateOrderStatus = "update_order_status"; // Cập nhật trạng thái đơn hàng
        public const string ExportOrder = "export_order";            // Xuất danh sách đơn hàng

        // === QUẢN LÝ SẢN PHẨM (PRODUCTS) ===
        public const string ViewProduct = "view_product";            // Xem danh sách sản phẩm
        public const string AddProduct = "add_product";              // Thêm sản phẩm mới
        public const string EditProduct = "edit_product";             // Sửa sản phẩm
        public const string DeleteProduct = "delete_product";        // Xóa sản phẩm
        public const string ManageCategory = "manage_category";      // Quản lý danh mục sản phẩm
        public const string ManageUnit = "manage_unit";              // Quản lý đơn vị tính

        // === QUẢN LÝ KHÁCH HÀNG (CUSTOMERS) ===
        public const string ViewCustomer = "view_customer";          // Xem danh sách khách hàng
        public const string AddCustomer = "add_customer";            // Thêm khách hàng
        public const string EditCustomer = "edit_customer";          // Sửa khách hàng
        public const string DeleteCustomer = "delete_customer";      // Xóa khách hàng
        public const string ViewCustomerHistory = "view_customer_history"; // Xem lịch sử mua hàng

        // === QUẢN LÝ KHO HÀNG (INVENTORY) ===
        public const string ViewInventory = "view_inventory";        // Xem tồn kho
        public const string ImportInventory = "import_inventory";    // Nhập hàng vào kho
        public const string ExportInventory = "export_inventory";    // Xuất hàng khỏi kho
        public const string AdjustInventory = "adjust_inventory";    // Điều chỉnh tồn kho
        public const string ViewStockAlert = "view_stock_alert";      // Xem cảnh báo tồn kho

        // === QUẢN LÝ NHÀ CUNG CẤP (SUPPLIERS) ===
        public const string ViewSupplier = "view_supplier";          // Xem danh sách nhà cung cấp
        public const string AddSupplier = "add_supplier";            // Thêm nhà cung cấp
        public const string EditSupplier = "edit_supplier";           // Sửa nhà cung cấp
        public const string DeleteSupplier = "delete_supplier";      // Xóa nhà cung cấp

        // === ĐỐI TÁC (PARTNER) ===
        public const string ViewPartner = "view_partner";              // Xem danh sách đối tác
        public const string ManagePartner = "manage_partner";          // Tạo/sửa/xóa đối tác
        public const string ManagePartnerPrice = "manage_partner_price"; // Quản lý bảng giá đối tác
        public const string ViewPartnerInvoice = "view_partner_invoice";      // Xem hóa đơn đối tác
        public const string ManagePartnerInvoice = "manage_partner_invoice";  // Tạo/hủy hóa đơn Draft
        public const string ConfirmPartnerInvoice = "confirm_partner_invoice"; // Xác nhận hóa đơn → phát sinh công nợ
        public const string ViewPartnerDebt = "view_partner_debt";            // Xem sổ công nợ & thanh toán đối tác
        public const string RecordPartnerPayment = "record_partner_payment";  // Ghi nhận thanh toán công nợ
        public const string AdjustPartnerDebt = "adjust_partner_debt";        // Điều chỉnh/đảo bút toán công nợ
        public const string ViewPartnerReceipt = "view_partner_receipt";      // Xem phiếu thu đối tác
        public const string CreatePartnerReceipt = "create_partner_receipt";  // Tạo phiếu thu Pending
        public const string ConfirmPartnerReceipt = "confirm_partner_receipt"; // Xác nhận/Từ chối/Hủy phiếu thu
        public const string AllocatePartnerPayment = "allocate_partner_payment"; // Phân bổ phiếu thu vào hóa đơn
        public const string MovePartnerAdvance = "move_partner_advance";      // Chuyển tiền chưa phân bổ sang ứng trước
        public const string UsePartnerAdvance = "use_partner_advance";        // Sử dụng số dư ứng trước
        public const string ViewPartnerReturn = "view_partner_return";        // Xem yêu cầu trả hàng đối tác
        public const string ManagePartnerReturn = "manage_partner_return";    // Tạo/gửi yêu cầu trả hàng
        public const string ApprovePartnerReturn = "approve_partner_return";  // Duyệt/từ chối yêu cầu trả hàng
        public const string ReceivePartnerReturn = "receive_partner_return";  // Ghi nhận & kiểm hàng trả
        public const string DecidePartnerReturnFinance = "decide_partner_return_finance"; // Chốt phương án tài chính hàng trả
        public const string UsePartnerCredit = "use_partner_credit";          // Dùng ReturnCredit/credit lot trả hóa đơn
        public const string ViewPartnerRefund = "view_partner_refund";        // Xem yêu cầu hoàn tiền đối tác
        public const string ApprovePartnerRefund = "approve_partner_refund";  // Duyệt/duyệt lại yêu cầu hoàn tiền
        public const string ExecutePartnerRefund = "execute_partner_refund";  // Ghi nhận kết quả chuyển tiền hoàn
        public const string ReversePartnerRefund = "reverse_partner_refund";  // Đảo khoản hoàn tiền đã thành công
        public const string ViewPartnerBank = "view_partner_bank";                  // Xem đối soát sao kê ngân hàng
        public const string ImportPartnerBank = "import_partner_bank";              // Import sao kê ngân hàng
        public const string MatchPartnerBank = "match_partner_bank";                // Ghép giao dịch với phiếu thu/Partner
        public const string ConfirmPartnerBank = "confirm_partner_bank";            // Xác nhận giao dịch đã đối soát
        public const string RejectPartnerBank = "reject_partner_bank";              // Từ chối giao dịch ngân hàng
        public const string ViewPartnerEmail = "view_partner_email";                // Xem lịch sử email thông báo Partner
        public const string RetryPartnerEmail = "retry_partner_email";              // Gửi lại email thông báo thất bại
        public const string CancelPartnerEmail = "cancel_partner_email";            // Hủy email đang chờ gửi
        public const string ViewPartnerReport = "view_partner_report";              // Xem báo cáo tài chính đối tác

        // === BÁO CÁO & THỐNG KÊ (REPORTS) ===
        public const string ViewReport = "view_report";              // Xem báo cáo
        public const string ViewRevenue = "view_revenue";            // Xem doanh thu
        public const string ViewProfit = "view_profit";              // Xem lợi nhuận
        public const string ExportReport = "export_report";          // Xuất báo cáo
        public const string ViewDashboard = "view_dashboard";        // Xem dashboard

        // === CÔNG NỢ (DEBT) ===
        public const string ViewDebt = "view_debt";                  // Xem công nợ
        public const string CollectPayment = "collect_payment";      // Thu tiền công nợ
        public const string ManageDebt = "manage_debt";              // Quản lý công nợ

        // === THU COD ===
        public const string CollectCODReceipt = "collect_cod_receipt";      // Thu tiền COD
        public const string VerifyCODReceipt = "verify_cod_receipt";        // Xác minh phiếu thu COD
        public const string RejectCODReceipt = "reject_cod_receipt";        // Từ chối phiếu thu COD
        public const string VoidCODReceipt = "void_cod_receipt";            // Vô hiệu hóa phiếu thu COD
        public const string ViewCODReceipt = "view_cod_receipt";            // Xem phiếu thu COD

        // === NGOẠI LỆ CÔNG NỢ (DEBT EXCEPTIONS) ===
        public const string ViewDebtException = "view_debt_exception";      // Xem ngoại lệ công nợ
        public const string ResolveDebtException = "resolve_debt_exception"; // Xử lý ngoại lệ công nợ

        // === QUẢN LÝ GIẢM GIÁ (DISCOUNTS) ===
        public const string ManageVoucher = "manage_voucher";        // Quản lý mã giảm giá
        public const string CreateVoucher = "create_voucher";        // Tạo mã giảm giá
        public const string EditVoucher = "edit_voucher";            // Sửa mã giảm giá
        public const string DeleteVoucher = "delete_voucher";        // Xóa mã giảm giá
        public const string ActivateVoucher = "activate_voucher";    // Kích hoạt/vô hiệu hóa voucher

        // === THANH TOÁN (PAYMENTS) ===
        public const string ViewPayment = "view_payment";            // Xem thanh toán
        public const string ProcessPayment = "process_payment";      // Xử lý thanh toán
        public const string RefundPayment = "refund_payment";        // Hoàn tiền

        // === DOANH NGHIỆP MỞ RỘNG (G0+) ===
        public const string AdjustRevenue = "adjust_revenue";              // Tạo/duyệt điều chỉnh doanh thu
        public const string ApproveStockDocument = "approve_stock_document"; // Duyệt chứng từ kho đặc biệt
        public const string ManageDailyNote = "manage_daily_note";        // Ghi chú báo cáo theo ngày
    }
}
