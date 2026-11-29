using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SV22T1080045.Shop.Abstractions.Interfaces;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.BusinessLayers.Services;

namespace SV22T1080045.Shop.BusinessLayers
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddBusinessLayers(this IServiceCollection services, IConfiguration? configuration = null, IHostEnvironment? environment = null)
        {
            services.AddScoped<IAccountService, AccountService>();
            services.AddScoped<IProductService, ProductService>();
            services.AddScoped<ICategoryService, CategoryService>();
            services.AddScoped<IUnitService, UnitService>();
            services.AddScoped<ICartService, CartService>();
            services.AddScoped<IVoucherService, VoucherService>();
            services.AddScoped<IWarehouseService, WarehouseService>();
            services.AddScoped<IOrderService, OrderService>();

            services.AddScoped<IRevenueReportService, RevenueReportService>();
            services.AddScoped<IManagementService, ManagementService>();
            services.AddScoped<IStaffService, StaffService>();
            services.AddScoped<ILegacyOrderService, LegacyOrderService>();
            services.AddScoped<IOperationalAlertService, OperationalAlertService>();
            services.AddScoped<IGuestOrderService, GuestOrderService>();
            services.AddScoped<IOtpService, OtpService>();
            services.AddScoped<IPasswordHasherService, PasswordHasherService>();
            services.AddScoped<IStartupSeedService, StartupSeedService>();
            services.AddScoped<ISystemService, SystemService>();
            // Dùng eSMS thật khi cấu hình đủ key; fallback FakeSmsService (chỉ dev, OTP không gửi đi)
            var smsApiKey = configuration?["Sms:ApiKey"];
            var smsSecretKey = configuration?["Sms:SecretKey"];
            if (!string.IsNullOrWhiteSpace(smsApiKey) && !string.IsNullOrWhiteSpace(smsSecretKey))
            {
                services.AddHttpClient("esms");
                // Fail-safe: chỉ "0" TƯỜNG MINH mới bật SMS thật (trừ tiền).
                // Thiếu/sai/rỗng → Sandbox (eSMS kiểm tra request, không gửi,
                // không trừ tiền). "1" hoặc mọi giá trị khác "0" đều là Sandbox.
                var smsSandbox = !string.Equals(configuration?["Sms:Sandbox"], "0", StringComparison.Ordinal);
                services.AddSingleton<ISmsService>(sp => new EsmsSmsService(
                    smsApiKey,
                    smsSecretKey,
                    sp.GetRequiredService<IHttpClientFactory>(),
                    sp.GetService<Microsoft.Extensions.Logging.ILogger<EsmsSmsService>>(),
                    smsSandbox));
            }
            else
            {
                // Mọi môi trường không phải Development thiếu Sms:* → fail-fast
                // ngay khi đăng ký service. Tránh FakeSmsService "câm" trả false
                // khiến OTP chết âm thầm ở Production/Staging.
                if (environment?.IsDevelopment() != true)
                    throw new InvalidOperationException(
                        "Thiếu cấu hình Sms:ApiKey/Sms:SecretKey. OTP và các tính năng SMS sẽ không hoạt động trên môi trường này.");
                services.AddSingleton<ISmsService, FakeSmsService>();
            }
            services.AddScoped<ICustomerDebtReportService, CustomerDebtReportService>();
            services.AddScoped<ICODReceiptService, CODReceiptService>();
            services.AddScoped<ICustomerDebtService, CustomerDebtService>();
            services.AddScoped<ICustomerService, CustomerService>();
            services.AddScoped<IInventoryService, InventoryService>();
            services.AddScoped<IProductReviewService, ProductReviewService>();
            services.AddScoped<IAuthTicketService, AuthTicketService>();
            // Hệ thống phân quyền
            services.AddMemoryCache();
            services.AddScoped<IPermissionService, PermissionService>();
            services.AddScoped<IPermissionAdministrationService, PermissionAdministrationService>();
            services.AddScoped<IDepartmentService, DepartmentService>();

            return services;
        }
    }
}
