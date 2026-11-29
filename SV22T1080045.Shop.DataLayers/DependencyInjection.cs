using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using SV22T1080045.Shop.Abstractions.Interfaces;
using SV22T1080045.Shop.DataLayers.Implements;

namespace SV22T1080045.Shop.DataLayers
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddDataLayers(
            this IServiceCollection services,
            string connectionString)
        {
            services.AddDbContext<ShopDbContext>(options =>
            {
                options.UseSqlServer(connectionString);
                // Không bật EnableRetryOnFailure: execution strategy retry không hỗ trợ
                // user-initiated transaction (BeginTransaction) — các service tài chính
                // (Order/CustomerDebt/CODReceipt/Staff/Inventory) bắt buộc transaction
                // nguyên tử. Bật retry sẽ làm mọi luồng này throw ngay khi chạy.
                options.EnableDetailedErrors();
            });

            services.AddScoped<IProductDAL, ProductDAL>();
            services.AddScoped<ICategoryDAL, CategoryDAL>();
            services.AddScoped<IUnitDAL, UnitDAL>();
            services.AddScoped<ICustomerDAL, CustomerDAL>();
            services.AddScoped<ISystemDAL, SystemDAL>();
            services.AddScoped<IOrderDAL, OrderDAL>();
            services.AddScoped<IRevenueReportDAL, RevenueReportDAL>();
            services.AddScoped<IManagementDAL, ManagementDAL>();
            services.AddScoped<IStaffDAL, StaffDAL>();
            services.AddScoped<ILegacyOrderDAL, LegacyOrderDAL>();
            services.AddScoped<IVoucherDAL, VoucherDAL>();
            services.AddScoped<IGuestOrderDAL, GuestOrderDAL>();
            services.AddScoped<IPhoneOtpDAL, PhoneOtpDAL>();
            services.AddScoped<IFileStorageService, LocalFileStorageService>();
            services.AddScoped<IWarehouseDAL, WarehouseDAL>();
            services.AddScoped<ICustomerDebtReportDAL, CustomerDebtReportDAL>();
            services.AddScoped<ICODReceiptDAL, CODReceiptDAL>();
            services.AddScoped<IDebtExceptionDAL, DebtExceptionDAL>();
            services.AddScoped<IProductReviewDAL, ProductReviewDAL>();

            services.AddScoped<IRoleDAL, RoleDAL>();
            services.AddScoped<IPermissionDAL, PermissionDAL>();
            services.AddScoped<IRolePermissionDAL, RolePermissionDAL>();
            services.AddScoped<IGroupDAL, GroupDAL>();
            services.AddScoped<IRoleGroupDAL, RoleGroupDAL>();
            services.AddScoped<IUserPermissionDAL, UserPermissionDAL>();
            services.AddScoped<IDepartmentDAL, DepartmentDAL>();

            return services;
        }
    }
}
