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
            // Development/Demo luôn dùng FakeSmsService: eSMS hiện không hỗ trợ
            // gửi OTP cho thuê bao cá nhân, và demo không được phát sinh request
            // hay chi phí SMS thật — kể cả khi User Secrets còn Sms:ApiKey/SecretKey.
            // Môi trường khác: eSMS thật khi đủ key; thiếu → fail-fast ngay khi
            // đăng ký service, tránh FakeSmsService "câm" trả false khiến OTP
            // chết âm thầm ở Production/Staging.
            if (environment?.IsDevelopment() == true)
            {
                services.AddSingleton<ISmsService, FakeSmsService>();
            }
            else
            {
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
                    throw new InvalidOperationException(
                        "Thiếu cấu hình Sms:ApiKey/Sms:SecretKey. OTP và các tính năng SMS sẽ không hoạt động trên môi trường này.");
                }
            }
            services.AddScoped<ICustomerDebtReportService, CustomerDebtReportService>();
            services.AddScoped<ICODReceiptService, CODReceiptService>();
            services.AddScoped<ICustomerDebtService, CustomerDebtService>();
            services.AddScoped<ICustomerService, CustomerService>();
            services.AddScoped<IInventoryService, InventoryService>();
            services.AddScoped<IProductReviewService, ProductReviewService>();
            services.AddScoped<IAuthTicketService, AuthTicketService>();
            services.AddScoped<IPartnerService, PartnerService>();
            services.AddScoped<IPartnerOrderService, PartnerOrderService>();
            services.AddScoped<IPartnerFinanceService, PartnerFinanceService>();
            services.AddScoped<IPartnerReturnService, PartnerReturnService>();
            services.AddScoped<IPartnerRefundService, PartnerRefundService>();
            services.AddScoped<IPartnerBankReconciliationService, PartnerBankReconciliationService>();

            // Email thông báo Partner (Phase 8): outbox + sender + dispatch.
            // SMTP thật khi cấu hình Email:Smtp:Host; ngược lại LogEmailSender
            // (Development: log & báo thành công; môi trường khác: Failed rõ ràng).
            var smtpHost = configuration?["Email:Smtp:Host"];
            if (!string.IsNullOrWhiteSpace(smtpHost))
            {
                services.AddSingleton<IEmailSender>(sp => new SmtpEmailSender(
                    smtpHost,
                    int.TryParse(configuration?["Email:Smtp:Port"], out var port) ? port : 587,
                    !string.Equals(configuration?["Email:Smtp:EnableSsl"], "false", StringComparison.OrdinalIgnoreCase),
                    configuration?["Email:Smtp:Username"],
                    configuration?["Email:Smtp:Password"],
                    configuration?["Email:Smtp:FromAddress"] ?? "no-reply@shop.local",
                    configuration?["Email:Smtp:FromName"] ?? "Trầm Hương Shop",
                    logger: sp.GetService<Microsoft.Extensions.Logging.ILogger<SmtpEmailSender>>()));
            }
            else
            {
                services.AddSingleton<IEmailSender>(sp => new LogEmailSender(
                    environment!, sp.GetService<Microsoft.Extensions.Logging.ILogger<LogEmailSender>>()));
            }
            services.AddScoped<IPartnerEmailNotifier, PartnerEmailNotifier>();
            services.AddScoped<IPartnerEmailService, PartnerEmailService>();
            services.AddScoped<IPartnerEmailDispatchService, PartnerEmailDispatchService>();
            services.AddScoped<IPartnerReportService, PartnerReportService>();

            // Hệ thống phân quyền
            services.AddMemoryCache();
            services.AddScoped<IPermissionService, PermissionService>();
            services.AddScoped<IPermissionAdministrationService, PermissionAdministrationService>();
            services.AddScoped<IDepartmentService, DepartmentService>();

            return services;
        }
    }
}
