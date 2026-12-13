using SV22T1080045.Shop.Abstractions.Interfaces;
using SV22T1080045.Shop.Abstractions.Models.Management;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.BusinessLayers.Services
{
    public class ManagementService : IManagementService
    {
        private readonly IManagementDAL _managementDAL;

        public ManagementService(IManagementDAL managementDAL)
        {
            _managementDAL = managementDAL;
        }

        public VoucherSaveResult CreateVoucher(Voucher voucher)
        {
            voucher.Code = voucher.Code?.Trim().ToUpperInvariant() ?? "";
            if (string.IsNullOrWhiteSpace(voucher.Code))
                return new VoucherSaveResult { Message = "Vui long nhap ma giam gia." };

            if (voucher.DiscountType == VoucherType.Percent && voucher.DiscountValue > 100)
                return new VoucherSaveResult { Message = "Giam theo phan tram khong duoc vuot qua 100%." };

            if (voucher.DiscountValue <= 0)
                return new VoucherSaveResult { Message = "Gia tri giam gia phai lon hon 0." };

            // VND nguyên: voucher FixedAmount là số tiền — không nhận số lẻ;
            // MaxDiscount là trần tiền VND nên cũng phải nguyên (mọi loại voucher).
            if (voucher.DiscountType == VoucherType.FixedAmount &&
                voucher.DiscountValue != decimal.Truncate(voucher.DiscountValue))
                return new VoucherSaveResult { Message = "Voucher giam theo so tien phai la so nguyen (VND)." };

            if (voucher.MaxDiscount.HasValue &&
                voucher.MaxDiscount.Value != decimal.Truncate(voucher.MaxDiscount.Value))
                return new VoucherSaveResult { Message = "Giam toi da phai la so nguyen (VND)." };

            if (voucher.MinOrderAmount < 0)
                return new VoucherSaveResult { Message = "Don hang toi thieu khong duoc am." };

            if (voucher.MaxUsage.HasValue && voucher.MaxUsage.Value < 1)
                return new VoucherSaveResult { Message = "So luot su dung phai lon hon 0." };

            if (_managementDAL.VoucherCodeExists(voucher.Code, voucher.Id))
                return new VoucherSaveResult { Message = "Ma giam gia nay da ton tai." };

            voucher.Description = string.IsNullOrWhiteSpace(voucher.Description) ? voucher.Code : voucher.Description.Trim();
            voucher.CreatedTime = DateTime.Now;
            voucher.IsDeleted = false;
            voucher.UsedCount = 0;

            voucher.Id = _managementDAL.AddVoucher(voucher);

            return new VoucherSaveResult
            {
                Success = voucher.Id > 0,
                Message = voucher.Id > 0 ? $"Da tao ma giam gia {voucher.Code}." : "Khong the tao ma giam gia.",
                Voucher = voucher
            };
        }

        public VoucherToggleResult ToggleVoucher(int id)
        {
            var voucher = _managementDAL.GetVoucher(id);
            if (voucher == null)
                return new VoucherToggleResult { Message = "Khong tim thay ma giam gia." };

            voucher.IsActive = !voucher.IsActive;
            if (!_managementDAL.SetVoucherActive(voucher.Id, voucher.IsActive))
                return new VoucherToggleResult { Message = "Khong cap nhat duoc ma giam gia." };

            return new VoucherToggleResult
            {
                Success = true,
                Voucher = voucher,
                Message = voucher.IsActive
                    ? $"Da bat ma giam gia {voucher.Code}."
                    : $"Da tat ma giam gia {voucher.Code}."
            };
        }

        public VoucherDeleteResult DeleteVoucher(int id)
        {
            var voucher = _managementDAL.GetVoucher(id);
            if (voucher == null)
                return new VoucherDeleteResult { Message = "Không tìm thấy mã giảm giá." };

            // Xóa mềm — chỉ đánh dấu đã xóa
            voucher.IsDeleted = true;
            if (!_managementDAL.SetVoucherDeleted(voucher.Id, true))
                return new VoucherDeleteResult { Message = "Không thể xóa mã giảm giá." };

            return new VoucherDeleteResult
            {
                Success = true,
                Message = $"Đã xóa mã giảm giá {voucher.Code}."
            };
        }

        public List<Voucher> ListVouchers(int take = 10) => _managementDAL.ListVouchers(take);

        public List<ManagementOrderData> ListRecentOrders(int take = 10) => _managementDAL.ListRecentOrders(take);

        public (List<ManagementOrderData> Orders, int TotalCount) ListOrdersPaginated(int page, int pageSize, int? status = null) =>
            _managementDAL.ListOrdersPaginated(page, pageSize, status);

        public int CountOrdersCreatedOn(DateTime date) => _managementDAL.CountOrdersCreatedOn(date);

        public List<CustomerManagementData> ListCustomers() => _managementDAL.ListCustomers();

        public List<CustomerPurchaseHistoryData> ListCustomerHistory(int customerId, int take) =>
            _managementDAL.ListCustomerHistory(customerId, take);

        public ManagementOrderDetailsData? GetOrderDetails(int orderId) => _managementDAL.GetOrderDetails(orderId);
    }
}
