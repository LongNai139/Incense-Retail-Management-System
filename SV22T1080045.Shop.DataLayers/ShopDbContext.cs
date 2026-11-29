using Microsoft.EntityFrameworkCore;
using SV22T1080045.Shop.DomainModels;
using SV22T1080045.Shop.DomainModels.Warehouse;

namespace SV22T1080045.Shop.DataLayers
{
    public class ShopDbContext : DbContext
    {
        public ShopDbContext(DbContextOptions<ShopDbContext> options) : base(options)
        {
        }

        // 1. Khai báo đầy đủ các bảng sẽ tạo trong SQL Server
        public DbSet<Category> Categories { get; set; }
        public DbSet<Product> Products { get; set; }
        public DbSet<Unit> Units { get; set; }
        public DbSet<Customer> Customers { get; set; } // Gộp cả Admin và Khách
        public DbSet<Order> Orders { get; set; }
        public DbSet<OrderDetail> OrderDetails { get; set; }
        public DbSet<GuestOrder> GuestOrders { get; set; }
        public DbSet<PhoneOtp> PhoneOtps { get; set; }
        public DbSet<Voucher> Vouchers { get; set; }
        public DbSet<ProductInventory> ProductInventories { get; set; }

        // Bảng quản lý kho
        public DbSet<StockTransaction> StockTransactions { get; set; }
        public DbSet<CustomerDebt> CustomerDebts { get; set; }
        public DbSet<CustomerDebtTransaction> CustomerDebtTransactions { get; set; }
        public DbSet<CODReceipt> CODReceipts { get; set; }
        public DbSet<CustomerPaymentReceipt> CustomerPaymentReceipts { get; set; }
        public DbSet<CustomerReceiptAllocation> CustomerReceiptAllocations { get; set; }
        public DbSet<FinancialRequest> FinancialRequests { get; set; }
        public DbSet<CustomerCreditAccount> CustomerCreditAccounts { get; set; }
        public DbSet<CustomerCreditTransaction> CustomerCreditTransactions { get; set; }
        public DbSet<CustomerRefundObligation> CustomerRefundObligations { get; set; }
        public DbSet<DebtException> DebtExceptions { get; set; }
        public DbSet<ProductReview> ProductReviews { get; set; }
        public DbSet<OrderActionLog> OrderActionLogs { get; set; }
        public DbSet<LoginTicket> LoginTickets { get; set; }
        public DbSet<RevenueTarget> RevenueTargets { get; set; }
        public DbSet<RevenueLedgerNote> RevenueLedgerNotes { get; set; }

        // Dữ liệu gốc Partner (Phase 1A)
        public DbSet<Partner> Partners { get; set; }
        public DbSet<PartnerPrice> PartnerPrices { get; set; }
        public DbSet<PartnerAuditLog> PartnerAuditLogs { get; set; }
        public DbSet<PartnerInvoice> PartnerInvoices { get; set; }
        public DbSet<PartnerInvoiceDetail> PartnerInvoiceDetails { get; set; }
        public DbSet<PartnerPayment> PartnerPayments { get; set; }
        public DbSet<PartnerPaymentAllocation> PartnerPaymentAllocations { get; set; }
        public DbSet<PartnerAdvanceLot> PartnerAdvanceLots { get; set; }
        public DbSet<PartnerAdvanceTransaction> PartnerAdvanceTransactions { get; set; }
        public DbSet<PartnerDebtEntry> PartnerDebtEntries { get; set; }
        public DbSet<PartnerReturn> PartnerReturns { get; set; }
        public DbSet<PartnerReturnLine> PartnerReturnLines { get; set; }
        public DbSet<PartnerRefundRequest> PartnerRefundRequests { get; set; }
        public DbSet<PartnerRefundSource> PartnerRefundSources { get; set; }
        public DbSet<PartnerRefundExecution> PartnerRefundExecutions { get; set; }
        public DbSet<PartnerBankImportBatch> PartnerBankImportBatches { get; set; }
        public DbSet<PartnerBankTransaction> PartnerBankTransactions { get; set; }
        public DbSet<PartnerEmailNotification> PartnerEmailNotifications { get; set; }
        public DbSet<PartnerEmailNotificationAttempt> PartnerEmailNotificationAttempts { get; set; }


        public DbSet<Role> Roles { get; set; }
        public DbSet<Permission> Permissions { get; set; }
        public DbSet<RolePermission> RolePermissions { get; set; }
        public DbSet<UserPermission> UserPermissions { get; set; }
        public DbSet<Department> Departments { get; set; }
        public DbSet<DepartmentAssignment> DepartmentAssignments { get; set; }

        // 2. Cấu hình thêm (Ví dụ: Tự tạo tài khoản Admin mặc định)
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // 👇 1. Cấu hình kiểu dữ liệu cho TIỀN TỆ (Sửa lỗi warning màu vàng)
            modelBuilder.Entity<Order>().Property(o => o.TotalAmount).HasColumnType("decimal(18,2)");
            modelBuilder.Entity<Order>().Property(o => o.DiscountAmount).HasColumnType("decimal(18,2)");
            modelBuilder.Entity<Order>().Property(o => o.FinalAmount).HasColumnType("decimal(18,2)");
            modelBuilder.Entity<Order>().Property(o => o.PaymentReceivedAmount).HasColumnType("decimal(18,2)");
            modelBuilder.Entity<Order>().Property(o => o.Note).HasMaxLength(500);
            modelBuilder.Entity<Order>().Property(o => o.PaymentTransactionNo).HasMaxLength(100);
            modelBuilder.Entity<Order>().Property(o => o.PaymentBankCode).HasMaxLength(50);
            modelBuilder.Entity<Order>().Property(o => o.PaymentResponseCode).HasMaxLength(20);
            modelBuilder.Entity<Order>().Property(o => o.IdempotencyKey).HasMaxLength(100);
            modelBuilder.Entity<Order>()
                .HasIndex(o => o.IdempotencyKey)
                .IsUnique()
                .HasDatabaseName("UX_Orders_IdempotencyKey")
                .HasFilter("[IdempotencyKey] IS NOT NULL");
            modelBuilder.Entity<OrderDetail>().Property(od => od.UnitPrice).HasColumnType("decimal(18,2)");
            modelBuilder.Entity<Order>()
                .HasIndex(o => new { o.Status, o.OrderDate })
                .HasDatabaseName("IX_Orders_Status_OrderDate");
            modelBuilder.Entity<Order>()
                .HasIndex(o => o.PartnerId)
                .HasDatabaseName("IX_Orders_PartnerId");
            modelBuilder.Entity<Order>()
                .HasOne(o => o.Partner)
                .WithMany()
                .HasForeignKey(o => o.PartnerId)
                .OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<OrderDetail>()
                .HasIndex(od => od.OrderId)
                .HasDatabaseName("IX_OrderDetails_OrderId");
            modelBuilder.Entity<Product>().Property(p => p.ImportPrice).HasColumnType("decimal(18,2)");
            modelBuilder.Entity<Product>().Property(p => p.SalePrice).HasColumnType("decimal(18,2)");
            modelBuilder.Entity<Product>().Property(p => p.DiscountPercent).HasColumnType("decimal(5,2)");
            modelBuilder.Entity<Product>().Property(p => p.OriginalPrice).HasColumnType("decimal(18,2)");
            modelBuilder.Entity<Product>().Property(p => p.PriceAfterDiscount).HasColumnType("decimal(18,2)");

            modelBuilder.Entity<RevenueTarget>(e =>
            {
                e.Property(t => t.TargetAmount).HasColumnType("decimal(18,2)");
                e.Property(t => t.Note).HasMaxLength(500);
                e.HasIndex(t => new { t.PeriodType, t.Year, t.Period })
                    .IsUnique()
                    .HasDatabaseName("UX_RevenueTargets_Period")
                    .HasFilter("[IsDeleted] = 0");
            });

            modelBuilder.Entity<RevenueLedgerNote>(e =>
            {
                e.Property(n => n.Note).HasMaxLength(500);
                e.HasIndex(n => n.NoteDate)
                    .IsUnique()
                    .HasDatabaseName("UX_RevenueLedgerNotes_Date")
                    .HasFilter("[IsDeleted] = 0");
            });

            modelBuilder.Entity<ProductInventory>(e =>
            {
                e.ToTable("ProductInventories");
                e.HasKey(x => x.ProductId);
                e.Property(x => x.Quantity).HasDefaultValue(0);
                e.Property(x => x.LowStockThreshold).HasDefaultValue(5);
                e.Property(x => x.UpdatedTime).HasDefaultValueSql("GETDATE()");

                e.HasOne(x => x.Product)
                 .WithOne(x => x.Inventory)
                 .HasForeignKey<ProductInventory>(x => x.ProductId)
                 .OnDelete(DeleteBehavior.Cascade);
            });

            // Tối ưu index cho Customer
            modelBuilder.Entity<Customer>()
                .HasIndex(c => c.Phone)
                .HasDatabaseName("IX_Customers_Phone");

            modelBuilder.Entity<Customer>()
                .HasIndex(c => new { c.Phone, c.IsDeleted })
                .HasDatabaseName("IX_Customers_Phone_IsDeleted");

            // 👇 2. Seed Data (Tạo Admin mẫu - Giữ nguyên cái cũ của bạn)
            modelBuilder.Entity<Customer>().HasData(
                new Customer
                {
                    Id = 1,
                    CustomerName = "Quản trị viên",
                    Phone = "0909123456",
                    // Hash PBKDF2-SHA256 của mật khẩu mặc định "123" — chỉ dành cho môi trường phát triển.
                    // PHẢI đổi mật khẩu ngay sau lần đăng nhập đầu tiên; không dùng trên production.
                    Password = "100000.MIiX8v5FOHb+XCfItthdqg==.KiL8wXQZC0cFumud1dddMpkcqYNA51Wj/ZhThfHaYgk=",
                    Role = "Admin",
                    Address = "Cửa hàng Hương Trầm",
                    IsDeleted = false,
                    // Giá trị cố định để seed deterministic — tránh migration sinh UpdateData mỗi lần scaffold.
                    CreatedTime = new DateTime(2024, 1, 1)
                }
            );

            // GuestOrders
            modelBuilder.Entity<GuestOrder>(e =>
            {
                e.ToTable("GuestOrders");
                e.HasKey(x => x.OrderId); // 1 đơn → 1 bản ghi guest

                e.Property(x => x.PhoneHash).HasMaxLength(64).IsRequired();
                e.Property(x => x.PhoneLastFour).HasMaxLength(4).IsRequired();

                e.HasIndex(x => x.PhoneHash); // query nhanh theo SĐT hash

                e.HasOne(x => x.Order)
                 .WithOne()
                 .HasForeignKey<GuestOrder>(x => x.OrderId)
                 .OnDelete(DeleteBehavior.Cascade);
            });

            // PhoneOtps
            modelBuilder.Entity<PhoneOtp>(e =>
            {
                e.ToTable("PhoneOtps");
                e.Property(x => x.Phone).HasMaxLength(15).IsRequired();
                e.Property(x => x.OtpCode).HasMaxLength(64).IsRequired();
                e.Property(x => x.Purpose).HasMaxLength(20).IsRequired();

                e.HasIndex(x => new { x.Phone, x.Purpose });
            });

            // Vouchers
            modelBuilder.Entity<Voucher>(e =>
            {
                e.ToTable("Vouchers");
                e.Property(x => x.Code).HasMaxLength(50).IsRequired();
                e.Property(x => x.DiscountValue).HasPrecision(18, 2);
                e.Property(x => x.MaxDiscount).HasPrecision(18, 2);
                e.Property(x => x.MinOrderAmount).HasPrecision(18, 2);

                e.HasIndex(x => x.Code).IsUnique();
            });

            // StockTransactions
            modelBuilder.Entity<StockTransaction>(e =>
            {
                e.ToTable("StockTransactions");
                e.Property(x => x.TransactionType).HasMaxLength(50).IsRequired();
                e.Property(x => x.UnitPrice).HasPrecision(18, 2);
                e.Property(x => x.ReferenceNumber).HasMaxLength(100);
                e.Property(x => x.Reason).HasMaxLength(500);

                e.HasIndex(x => x.ProductId);
                e.HasIndex(x => x.RelatedOrderDetailId);
                e.HasIndex(x => x.TransactionDate);
                e.HasIndex(x => x.TransactionType);
                e.HasIndex(x => x.ReferenceNumber)
                    .IsUnique()
                    .HasDatabaseName("UX_StockTransactions_PartialReturnRef")
                    .HasFilter("[TransactionType] = 'Return' AND [RelatedOrderDetailId] IS NOT NULL");
            });



            // CustomerDebts
            modelBuilder.Entity<CustomerDebt>(e =>
            {
                e.ToTable("CustomerDebts");
                e.Property(x => x.OrderCode).HasMaxLength(50);
                e.Property(x => x.OrderAmount).HasPrecision(18, 2);
                e.Property(x => x.DebtAmount).HasPrecision(18, 2);
                e.Property(x => x.PaidAmount).HasPrecision(18, 2);
                e.Property(x => x.ClosedAmount).HasPrecision(18, 2);
                e.Property(x => x.PaymentReference).HasMaxLength(100);
                e.Property(x => x.Status).HasMaxLength(50).IsRequired();
                e.Property(x => x.Notes).HasMaxLength(500);

                e.HasIndex(x => x.CustomerId);
                e.HasIndex(x => x.DueDate);
                e.HasIndex(x => x.Status);
                e.HasIndex(x => new { x.CustomerId, x.OrderId })
                    .IsUnique()
                    .HasFilter("[OrderId] IS NOT NULL");
            });

            // CustomerDebtTransactions
            modelBuilder.Entity<CustomerDebtTransaction>(e =>
            {
                e.ToTable("CustomerDebtTransactions");
                e.Property(x => x.TransactionType).HasMaxLength(20).IsRequired();
                e.Property(x => x.Amount).HasPrecision(18, 2);
                e.Property(x => x.BalanceAfter).HasPrecision(18, 2);
                e.Property(x => x.Reference).HasMaxLength(100);
                e.Property(x => x.Description).HasMaxLength(500);

                e.HasIndex(x => x.CustomerDebtId);
                e.HasIndex(x => x.OrderId);
                e.HasIndex(x => x.TransactionDate);
                e.HasIndex(x => x.CreatedTime);
                e.HasIndex(x => x.Reference)
                    .IsUnique()
                    .HasDatabaseName("UX_CustomerDebtTransactions_Reference")
                    .HasFilter("[Reference] IS NOT NULL AND [IsDeleted] = 0");
            });

            // CODReceipts
            modelBuilder.Entity<CODReceipt>(e =>
            {
                e.ToTable("CODReceipts");
                e.Property(x => x.ReceiptCode).HasMaxLength(50).IsRequired();
                e.Property(x => x.Amount).HasPrecision(18, 2).IsRequired();
                e.Property(x => x.PaymentMethod).HasMaxLength(30).IsRequired();
                e.Property(x => x.Status).HasMaxLength(20).IsRequired();
                e.Property(x => x.Reference).HasMaxLength(100);
                e.Property(x => x.Description).HasMaxLength(500);
                e.Property(x => x.RejectionReason).HasMaxLength(500);
                e.Property(x => x.VoidReason).HasMaxLength(500);
                e.Property(x => x.IdempotencyKey).HasMaxLength(100).IsRequired();
                e.Property(x => x.RowVersion).IsRowVersion();

                e.HasIndex(x => x.ReceiptCode).IsUnique();
                e.HasIndex(x => new { x.OrderId, x.IdempotencyKey }).IsUnique();
                e.HasIndex(x => new { x.OrderId, x.Status });

                e.HasOne(x => x.Order)
                 .WithMany()
                 .HasForeignKey(x => x.OrderId)
                 .OnDelete(DeleteBehavior.Restrict);
            });

            // CustomerPaymentReceipts (G2.1 — phiếu thu khách hàng)
            modelBuilder.Entity<CustomerPaymentReceipt>(e =>
            {
                e.ToTable("CustomerPaymentReceipts");
                e.Property(x => x.ReceiptCode).HasMaxLength(50).IsRequired();
                e.Property(x => x.TotalAmount).HasPrecision(18, 2).IsRequired();
                e.Property(x => x.PaymentMethod).HasMaxLength(30).IsRequired();
                e.Property(x => x.Status).HasMaxLength(20).IsRequired();
                e.Property(x => x.Reference).HasMaxLength(100);
                e.Property(x => x.Description).HasMaxLength(500);
                e.Property(x => x.IdempotencyKey).HasMaxLength(100).IsRequired();
                e.Property(x => x.RequestFingerprint).HasMaxLength(64).IsRequired();
                e.Property(x => x.VoidReason).HasMaxLength(500);

                e.HasIndex(x => x.ReceiptCode).IsUnique();
                e.HasIndex(x => x.IdempotencyKey).IsUnique();
                e.HasIndex(x => new { x.CustomerId, x.CreatedAt });
                e.HasIndex(x => x.Status);
            });

            // CustomerReceiptAllocations (G2.1)
            modelBuilder.Entity<CustomerReceiptAllocation>(e =>
            {
                e.ToTable("CustomerReceiptAllocations");
                e.Property(x => x.Amount).HasPrecision(18, 2).IsRequired();
                e.Property(x => x.AllocationKey).HasMaxLength(150).IsRequired();
                e.Property(x => x.Status).HasMaxLength(20).IsRequired();
                e.Property(x => x.ReversalReference).HasMaxLength(100);

                e.HasIndex(x => x.AllocationKey).IsUnique();
                e.HasIndex(x => x.ReceiptId);
                e.HasIndex(x => x.CustomerDebtId);
                e.HasIndex(x => x.DebtTransactionId);

                e.HasOne(x => x.Receipt)
                 .WithMany(x => x.Allocations)
                 .HasForeignKey(x => x.ReceiptId)
                 .OnDelete(DeleteBehavior.Restrict);

                e.HasOne(x => x.CustomerDebt)
                 .WithMany()
                 .HasForeignKey(x => x.CustomerDebtId)
                 .OnDelete(DeleteBehavior.Restrict);

                e.HasOne(x => x.DebtTransaction)
                 .WithMany()
                 .HasForeignKey(x => x.DebtTransactionId)
                 .OnDelete(DeleteBehavior.Restrict);
            });

            // FinancialRequests (G2 — idempotency cấp request)
            modelBuilder.Entity<FinancialRequest>(e =>
            {
                e.ToTable("FinancialRequests");
                e.Property(x => x.RequestKey).HasMaxLength(100).IsRequired();
                e.Property(x => x.RequestType).HasMaxLength(50).IsRequired();
                e.Property(x => x.RequestFingerprint).HasMaxLength(64).IsRequired();
                e.Property(x => x.Status).HasMaxLength(20).IsRequired();

                e.HasIndex(x => x.RequestKey).IsUnique();
                e.HasIndex(x => new { x.RequestType, x.CreatedAt });
            });

            // CustomerCreditAccounts (G2.2 — số dư tín dụng cache)
            modelBuilder.Entity<CustomerCreditAccount>(e =>
            {
                e.ToTable("CustomerCreditAccounts");
                e.Property(x => x.Balance).HasPrecision(18, 2).IsRequired();

                e.HasIndex(x => x.CustomerId).IsUnique();
            });

            // CustomerCreditTransactions (G2.2 — sổ tín dụng authoritative)
            modelBuilder.Entity<CustomerCreditTransaction>(e =>
            {
                e.ToTable("CustomerCreditTransactions");
                e.Property(x => x.TransactionType).HasMaxLength(30).IsRequired();
                e.Property(x => x.Amount).HasPrecision(18, 2).IsRequired();
                e.Property(x => x.BalanceAfter).HasPrecision(18, 2).IsRequired();
                e.Property(x => x.Reference).HasMaxLength(150);
                e.Property(x => x.Description).HasMaxLength(500);
                e.Property(x => x.AllocationKey).HasMaxLength(150);

                e.HasIndex(x => x.CustomerCreditAccountId);
                e.HasIndex(x => x.CustomerId);
                e.HasIndex(x => x.CustomerDebtId);
                e.HasIndex(x => x.SourceCreditTransactionId);
                e.HasIndex(x => x.TransactionDate);
                e.HasIndex(x => x.Reference)
                    .IsUnique()
                    .HasDatabaseName("UX_CustomerCreditTransactions_Reference")
                    .HasFilter("[Reference] IS NOT NULL AND [IsDeleted] = 0");
                e.HasIndex(x => x.AllocationKey)
                    .IsUnique()
                    .HasDatabaseName("UX_CustomerCreditTransactions_AllocationKey")
                    .HasFilter("[AllocationKey] IS NOT NULL AND [IsDeleted] = 0");

                e.HasOne<CustomerCreditAccount>()
                 .WithMany()
                 .HasForeignKey(x => x.CustomerCreditAccountId)
                 .OnDelete(DeleteBehavior.Restrict);
            });

            // CustomerRefundObligations (G2.3.1 — nghĩa vụ hoàn tiền khi void phiếu thu)
            modelBuilder.Entity<CustomerRefundObligation>(e =>
            {
                e.ToTable("CustomerRefundObligations");
                e.Property(x => x.Amount).HasPrecision(18, 2).IsRequired();
                e.Property(x => x.RefundedAmount).HasPrecision(18, 2).IsRequired();
                e.Property(x => x.PaymentMethod).HasMaxLength(30).IsRequired();
                e.Property(x => x.Status).HasMaxLength(20).IsRequired();
                e.Property(x => x.Source).HasMaxLength(20);
                e.Property(x => x.Reason).HasMaxLength(500).IsRequired();
                e.Property(x => x.Reference).HasMaxLength(100);

                // Một nghĩa vụ per (ReceiptId, OrderId): void dùng OrderId=NULL
                // (SQL Server duy nhất coi NULL là giá trị → tối đa 1 row/phiếu).
                e.HasIndex(x => new { x.ReceiptId, x.OrderId })
                    .IsUnique()
                    .HasDatabaseName("UX_CustomerRefundObligations_ReceiptOrder")
                    .HasFilter("[IsDeleted] = 0");
                e.HasIndex(x => x.OrderId);
                e.HasIndex(x => x.Reference)
                    .IsUnique()
                    .HasDatabaseName("UX_CustomerRefundObligations_Reference")
                    .HasFilter("[Reference] IS NOT NULL AND [IsDeleted] = 0");
                e.HasIndex(x => new { x.CustomerId, x.Status });

                e.HasOne(x => x.Receipt)
                 .WithMany()
                 .HasForeignKey(x => x.ReceiptId)
                 .OnDelete(DeleteBehavior.Restrict);
            });

            // DebtExceptions
            modelBuilder.Entity<DebtException>(e =>
            {
                e.ToTable("DebtExceptions");
                e.Property(x => x.ExceptionType).HasMaxLength(40).IsRequired();
                e.Property(x => x.OrderCode).HasMaxLength(50);
                e.Property(x => x.TotalAmount).HasPrecision(18, 2).IsRequired();
                e.Property(x => x.DiscountAmount).HasPrecision(18, 2).IsRequired();
                e.Property(x => x.FinalAmount).HasPrecision(18, 2).IsRequired();
                e.Property(x => x.VoucherCode).HasMaxLength(50);
                e.Property(x => x.Description).HasMaxLength(1000).IsRequired();
                e.Property(x => x.Status).HasMaxLength(20).IsRequired();
                e.Property(x => x.ResolutionNotes).HasMaxLength(1000);
                e.Property(x => x.RowVersion).IsRowVersion();

                e.HasIndex(x => new { x.OrderId, x.ExceptionType, x.Status });
                e.HasIndex(x => new { x.OrderId, x.ExceptionType })
                    .IsUnique()
                    .HasFilter("[Status] IN ('Pending','Reviewed')");

                e.HasOne(x => x.Order)
                 .WithMany()
                 .HasForeignKey(x => x.OrderId)
                 .OnDelete(DeleteBehavior.Restrict);
            });

            // ============================================================================
            // Cấu hình hệ thống phân quyền
            // ============================================================================

            // Roles
            modelBuilder.Entity<Role>(e =>
            {
                e.ToTable("Roles");
                e.Property(x => x.Name).HasMaxLength(50).IsRequired();
                e.Property(x => x.DisplayName).HasMaxLength(100).IsRequired();
                e.Property(x => x.Description).HasMaxLength(500);

                e.HasIndex(x => x.Name).IsUnique();
            });

            // Permissions
            modelBuilder.Entity<Permission>(e =>
            {
                e.ToTable("Permissions");
                e.Property(x => x.Code).HasMaxLength(100).IsRequired();
                e.Property(x => x.DisplayName).HasMaxLength(100).IsRequired();
                e.Property(x => x.Description).HasMaxLength(500);
                e.Property(x => x.Module).HasMaxLength(50);

                e.HasIndex(x => x.Code).IsUnique();
                e.HasIndex(x => x.Module);
            });

            // RolePermissions (quan hệ nhiều-nhiều)
            modelBuilder.Entity<RolePermission>(e =>
            {
                e.ToTable("RolePermissions");
                e.HasKey(x => new { x.RoleId, x.PermissionId });

                e.HasOne(x => x.Role)
                 .WithMany(x => x.RolePermissions)
                 .HasForeignKey(x => x.RoleId)
                 .OnDelete(DeleteBehavior.Cascade);

                e.HasOne(x => x.Permission)
                 .WithMany(x => x.RolePermissions)
                 .HasForeignKey(x => x.PermissionId)
                 .OnDelete(DeleteBehavior.Cascade);

                e.HasIndex(x => x.PermissionId);
            });

            // UserPermissions
            modelBuilder.Entity<UserPermission>(e =>
            {
                e.ToTable("UserPermissions");
                e.HasKey(x => new { x.UserId, x.PermissionId });

                e.HasOne(x => x.User)
                 .WithMany(x => x.UserPermissions)
                 .HasForeignKey(x => x.UserId)
                 .OnDelete(DeleteBehavior.Cascade);

                e.HasOne(x => x.Permission)
                 .WithMany(x => x.UserPermissions)
                 .HasForeignKey(x => x.PermissionId)
                 .OnDelete(DeleteBehavior.Cascade);

                e.HasIndex(x => x.PermissionId);
                e.HasIndex(x => x.ExpiresAt);
            });

            // OrderActionLogs — audit hành động quản trị trên đơn (quy trình cũ)
            modelBuilder.Entity<OrderActionLog>(e =>
            {
                e.ToTable("OrderActionLogs");
                e.Property(x => x.Action).HasMaxLength(40).IsRequired();
                e.Property(x => x.Reason).HasMaxLength(500);
                e.Property(x => x.Details).HasMaxLength(1000);

                e.HasIndex(x => x.OrderId);
                e.HasIndex(x => x.CreatedTime);

                e.HasOne(x => x.Order)
                 .WithMany()
                 .HasForeignKey(x => x.OrderId)
                 .OnDelete(DeleteBehavior.Restrict);
            });

            // LoginTickets — vé đăng nhập một lần storefront → backoffice
            modelBuilder.Entity<LoginTicket>(e =>
            {
                e.ToTable("LoginTickets");
                e.Property(x => x.TicketHash).HasMaxLength(64).IsRequired();
                e.Property(x => x.Purpose).HasMaxLength(40).IsRequired();
                e.Property(x => x.ReturnUrl).HasMaxLength(200);

                e.HasIndex(x => x.TicketHash).IsUnique();
                e.HasIndex(x => x.ExpiresAt);
            });

            // ProductReviews
            modelBuilder.Entity<ProductReview>(e =>
            {
                e.ToTable("ProductReviews");
                e.Property(x => x.CustomerName).HasMaxLength(100);
                e.Property(x => x.Content).HasMaxLength(1000).IsRequired();
                e.Property(x => x.CreatedAt).HasDefaultValueSql("GETDATE()");

                e.HasIndex(x => x.ProductId);
                e.HasIndex(x => new { x.ProductId, x.IsDeleted });

                e.HasOne(x => x.Product)
                 .WithMany()
                 .HasForeignKey(x => x.ProductId)
                 .OnDelete(DeleteBehavior.Cascade);
            });

            // Cập nhật Customer để hỗ trợ các FK mới
            modelBuilder.Entity<Customer>()
                .HasIndex(x => x.RoleId);

            // ============================================================================
            // Dữ liệu gốc Partner — Thiết kế kỹ thuật §3.1, §3.2, §3.11
            // ============================================================================
            modelBuilder.Entity<Partner>(e =>
            {
                e.ToTable("Partners");
                e.Property(x => x.PartnerCode).HasMaxLength(20).IsRequired();
                e.Property(x => x.CompanyName).HasMaxLength(200).IsRequired();
                e.Property(x => x.TaxCode).HasMaxLength(20);
                e.Property(x => x.ContactName).HasMaxLength(100);
                e.Property(x => x.Phone).HasMaxLength(20);
                e.Property(x => x.Email).HasMaxLength(200);
                e.Property(x => x.Address).HasMaxLength(500);
                e.Property(x => x.Status).HasMaxLength(20).IsRequired();
                e.Property(x => x.CreditLimit).HasPrecision(18, 2);
                e.Property(x => x.DefaultPaymentArrangement).HasMaxLength(20).IsRequired();
                e.Property(x => x.Notes).HasMaxLength(1000);

                e.HasIndex(x => x.PartnerCode)
                    .IsUnique()
                    .HasFilter("[IsDeleted] = 0")
                    .HasDatabaseName("UX_Partners_PartnerCode");
                e.HasIndex(x => x.TaxCode)
                    .IsUnique()
                    .HasFilter("[TaxCode] IS NOT NULL AND [IsDeleted] = 0")
                    .HasDatabaseName("UX_Partners_TaxCode");
                e.HasIndex(x => x.Phone);
                e.HasIndex(x => x.Status);
            });

            modelBuilder.Entity<PartnerPrice>(e =>
            {
                e.ToTable("PartnerPrices");
                e.Property(x => x.UnitPrice).HasPrecision(18, 2);

                e.HasIndex(x => new { x.ProductId, x.PartnerId, x.EffectiveFrom })
                    .IsUnique()
                    .HasFilter("[IsDeleted] = 0")
                    .HasDatabaseName("UX_PartnerPrices_Product_Partner_EffectiveFrom");
                e.HasIndex(x => new { x.ProductId, x.PartnerId, x.EffectiveFrom, x.EffectiveTo })
                    .HasDatabaseName("IX_PartnerPrices_Overlap");
                e.HasIndex(x => x.PartnerId);

                e.HasOne(x => x.Product)
                    .WithMany()
                    .HasForeignKey(x => x.ProductId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<PartnerAuditLog>(e =>
            {
                e.ToTable("PartnerAuditLogs");
                e.Property(x => x.Action).HasMaxLength(50).IsRequired();
                e.Property(x => x.EntityType).HasMaxLength(50).IsRequired();
                e.Property(x => x.Reason).HasMaxLength(500);
                e.Property(x => x.Result).HasMaxLength(20).IsRequired();
                e.Property(x => x.BeforeData).HasColumnType("nvarchar(max)");
                e.Property(x => x.AfterData).HasColumnType("nvarchar(max)");

                e.HasIndex(x => new { x.PartnerId, x.CreatedTime })
                    .HasDatabaseName("IX_PartnerAuditLogs_Partner_Time");
                e.HasIndex(x => new { x.EntityType, x.EntityId })
                    .HasDatabaseName("IX_PartnerAuditLogs_Entity");
                e.HasIndex(x => new { x.Action, x.CreatedTime })
                    .HasDatabaseName("IX_PartnerAuditLogs_Action_Time");
            });

            // Tài chính Partner — Phase 3: hóa đơn, thanh toán, sổ công nợ append-only
            modelBuilder.Entity<PartnerInvoice>(e =>
            {
                e.ToTable("PartnerInvoices");
                e.Property(x => x.InvoiceCode).HasMaxLength(30).IsRequired();
                e.Property(x => x.Note).HasMaxLength(500);
                e.Property(x => x.IdempotencyKey).HasMaxLength(100);
                e.Property(x => x.TotalAmount).HasPrecision(18, 2);

                e.HasIndex(x => x.InvoiceCode)
                    .IsUnique()
                    .HasFilter("[IsDeleted] = 0")
                    .HasDatabaseName("UX_PartnerInvoices_InvoiceCode");
                e.HasIndex(x => x.OrderId)
                    .IsUnique()
                    .HasFilter("[IsDeleted] = 0 AND [Status] <> -1")
                    .HasDatabaseName("UX_PartnerInvoices_OrderId");
                e.HasIndex(x => x.IdempotencyKey)
                    .IsUnique()
                    .HasFilter("[IdempotencyKey] IS NOT NULL")
                    .HasDatabaseName("UX_PartnerInvoices_IdempotencyKey");
                e.HasIndex(x => new { x.PartnerId, x.Status, x.InvoiceDate })
                    .HasDatabaseName("IX_PartnerInvoices_Partner_Status_Date");

                e.HasOne(x => x.Partner).WithMany().HasForeignKey(x => x.PartnerId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(x => x.Order).WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<PartnerInvoiceDetail>(e =>
            {
                e.ToTable("PartnerInvoiceDetails");
                e.Property(x => x.ProductName).HasMaxLength(200).IsRequired();
                e.Property(x => x.UnitPrice).HasPrecision(18, 2);
                e.Property(x => x.LineTotal).HasPrecision(18, 2);

                e.HasIndex(x => x.InvoiceId).HasDatabaseName("IX_PartnerInvoiceDetails_InvoiceId");
                e.HasOne(x => x.Invoice).WithMany(i => i.Details).HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<PartnerPayment>(e =>
            {
                e.ToTable("PartnerPayments");
                e.Property(x => x.PaymentCode).HasMaxLength(30).IsRequired();
                e.Property(x => x.Amount).HasPrecision(18, 2);
                e.Property(x => x.ReferenceNo).HasMaxLength(100);
                e.Property(x => x.StatusReason).HasMaxLength(500);
                e.Property(x => x.Note).HasMaxLength(500);
                e.Property(x => x.IdempotencyKey).HasMaxLength(100);
                // Phase 4: dữ liệu cũ (Phase 3) mặc định Confirmed
                e.Property(x => x.Status).HasDefaultValue(PartnerReceiptStatuses.Confirmed);

                e.HasIndex(x => x.PaymentCode)
                    .IsUnique()
                    .HasFilter("[IsDeleted] = 0")
                    .HasDatabaseName("UX_PartnerPayments_PaymentCode");
                e.HasIndex(x => x.IdempotencyKey)
                    .IsUnique()
                    .HasFilter("[IdempotencyKey] IS NOT NULL")
                    .HasDatabaseName("UX_PartnerPayments_IdempotencyKey");
                e.HasIndex(x => new { x.PartnerId, x.PaidAt })
                    .HasDatabaseName("IX_PartnerPayments_Partner_PaidAt");
                e.HasIndex(x => new { x.PartnerId, x.Status })
                    .HasDatabaseName("IX_PartnerPayments_Partner_Status");

                e.HasOne(x => x.Partner).WithMany().HasForeignKey(x => x.PartnerId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<PartnerPaymentAllocation>(e =>
            {
                e.ToTable("PartnerPaymentAllocations");
                e.Property(x => x.Amount).HasPrecision(18, 2);
                e.Property(x => x.ReversalReason).HasMaxLength(500);

                e.HasIndex(x => x.PaymentId).HasDatabaseName("IX_PartnerPaymentAllocations_PaymentId");
                e.HasIndex(x => x.InvoiceId).HasDatabaseName("IX_PartnerPaymentAllocations_InvoiceId");
                e.HasIndex(x => new { x.PaymentId, x.InvoiceId })
                    .HasDatabaseName("IX_PartnerPaymentAllocations_Payment_Invoice");

                e.HasOne(x => x.Payment).WithMany(p => p.Allocations)
                    .HasForeignKey(x => x.PaymentId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(x => x.Invoice).WithMany()
                    .HasForeignKey(x => x.InvoiceId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<PartnerAdvanceLot>(e =>
            {
                e.ToTable("PartnerAdvanceLots");
                e.Property(x => x.OriginalAmount).HasPrecision(18, 2);
                e.Property(x => x.ReversalReason).HasMaxLength(500);
                e.Property(x => x.SourceType).HasDefaultValue(PartnerCreditSources.Advance);

                e.HasIndex(x => x.PaymentId).HasDatabaseName("IX_PartnerAdvanceLots_PaymentId");
                e.HasIndex(x => new { x.PartnerId, x.SourceType, x.CreatedTime })
                    .HasDatabaseName("IX_PartnerAdvanceLots_Partner_Source_Time");

                e.HasOne(x => x.Partner).WithMany().HasForeignKey(x => x.PartnerId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(x => x.Payment).WithMany().HasForeignKey(x => x.PaymentId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<PartnerAdvanceTransaction>(e =>
            {
                e.ToTable("PartnerAdvanceTransactions");
                e.Property(x => x.Amount).HasPrecision(18, 2);
                e.Property(x => x.Reason).HasMaxLength(500);
                e.Property(x => x.SourceType).HasDefaultValue(PartnerCreditSources.Advance);

                e.HasIndex(x => x.LotId).HasDatabaseName("IX_PartnerAdvanceTransactions_LotId");
                e.HasIndex(x => new { x.PartnerId, x.CreatedTime })
                    .HasDatabaseName("IX_PartnerAdvanceTransactions_Partner_Time");
                e.HasIndex(x => x.InvoiceId).HasDatabaseName("IX_PartnerAdvanceTransactions_InvoiceId");
                e.HasIndex(x => x.RelatedTxnId).HasDatabaseName("IX_PartnerAdvanceTransactions_RelatedTxn");

                e.HasOne(x => x.Lot).WithMany().HasForeignKey(x => x.LotId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(x => x.Partner).WithMany().HasForeignKey(x => x.PartnerId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<PartnerDebtEntry>(e =>
            {
                e.ToTable("PartnerDebtEntries");
                e.Property(x => x.Amount).HasPrecision(18, 2);
                e.Property(x => x.ReferenceType).HasMaxLength(20).IsRequired();
                e.Property(x => x.Reason).HasMaxLength(500);
                e.Property(x => x.IdempotencyKey).HasMaxLength(100);

                // Append-only: không duy nhất trên IdempotencyKey NULL trùng nhau —
                // filtered duy nhất chỉ chặn key trùng khi cùng có giá trị.
                e.HasIndex(x => x.IdempotencyKey)
                    .IsUnique()
                    .HasFilter("[IdempotencyKey] IS NOT NULL")
                    .HasDatabaseName("UX_PartnerDebtEntries_IdempotencyKey");
                e.HasIndex(x => new { x.PartnerId, x.CreatedTime })
                    .HasDatabaseName("IX_PartnerDebtEntries_Partner_Time");
                e.HasIndex(x => new { x.ReferenceType, x.ReferenceId })
                    .HasDatabaseName("IX_PartnerDebtEntries_Reference");
                e.HasIndex(x => x.RelatedEntryId)
                    .HasDatabaseName("IX_PartnerDebtEntries_RelatedEntry");

                e.HasOne(x => x.Partner).WithMany().HasForeignKey(x => x.PartnerId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<PartnerReturn>(e =>
            {
                e.ToTable("PartnerReturns");
                e.Property(x => x.ReturnCode).HasMaxLength(30).IsRequired();
                e.Property(x => x.Reason).HasMaxLength(500).IsRequired();
                e.Property(x => x.FinanceNote).HasMaxLength(500);
                e.Property(x => x.UpdatedTime);

                e.HasIndex(x => x.ReturnCode).IsUnique();
                e.HasIndex(x => new { x.PartnerId, x.Status })
                    .HasDatabaseName("IX_PartnerReturns_Partner_Status");
                e.HasIndex(x => x.OrderId)
                    .HasDatabaseName("IX_PartnerReturns_OrderId");
                e.HasIndex(x => x.PartnerInvoiceId)
                    .HasDatabaseName("IX_PartnerReturns_InvoiceId");

                e.HasOne(x => x.Partner).WithMany().HasForeignKey(x => x.PartnerId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(x => x.Order).WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(x => x.PartnerInvoice).WithMany().HasForeignKey(x => x.PartnerInvoiceId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<PartnerReturnLine>(e =>
            {
                e.ToTable("PartnerReturnLines");
                e.Property(x => x.UnitPrice).HasPrecision(18, 2);
                e.Property(x => x.CreditAmount).HasPrecision(18, 2);

                e.HasIndex(x => x.OrderDetailId)
                    .HasDatabaseName("IX_PartnerReturnLines_OrderDetailId");
                e.HasIndex(x => x.PartnerReturnId)
                    .HasDatabaseName("IX_PartnerReturnLines_PartnerReturnId");

                e.HasOne(x => x.PartnerReturn).WithMany(r => r.Lines)
                    .HasForeignKey(x => x.PartnerReturnId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.OrderDetail).WithMany().HasForeignKey(x => x.OrderDetailId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<PartnerRefundRequest>(e =>
            {
                e.ToTable("PartnerRefundRequests");
                e.Property(x => x.Amount).HasPrecision(18, 2);
                e.Property(x => x.Reason).HasMaxLength(500);

                e.HasIndex(x => x.PartnerReturnId)
                    .HasDatabaseName("IX_PartnerRefundRequests_PartnerReturnId");
                e.HasIndex(x => x.PartnerId)
                    .HasDatabaseName("IX_PartnerRefundRequests_PartnerId");

                e.HasOne(x => x.PartnerReturn).WithMany().HasForeignKey(x => x.PartnerReturnId).OnDelete(DeleteBehavior.Restrict);
                e.HasOne(x => x.Partner).WithMany().HasForeignKey(x => x.PartnerId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<PartnerRefundSource>(e =>
            {
                e.ToTable("PartnerRefundSources");
                e.Property(x => x.Amount).HasPrecision(18, 2);

                e.HasIndex(x => x.RefundRequestId)
                    .HasDatabaseName("IX_PartnerRefundSources_RefundRequestId");
                e.HasIndex(x => x.PaymentId)
                    .HasDatabaseName("IX_PartnerRefundSources_PaymentId");

                e.HasOne(x => x.RefundRequest).WithMany(r => r.Sources)
                    .HasForeignKey(x => x.RefundRequestId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(x => x.Payment).WithMany().HasForeignKey(x => x.PaymentId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<PartnerRefundExecution>(e =>
            {
                e.ToTable("PartnerRefundExecutions");
                e.Property(x => x.Amount).HasPrecision(18, 2);
                e.Property(x => x.ReferenceNo).HasMaxLength(100);
                e.Property(x => x.Note).HasMaxLength(500);

                e.HasIndex(x => x.RefundRequestId)
                    .HasDatabaseName("IX_PartnerRefundExecutions_RefundRequestId");

                e.HasOne(x => x.RefundRequest).WithMany(r => r.Executions)
                    .HasForeignKey(x => x.RefundRequestId).OnDelete(DeleteBehavior.Cascade);
            });

            // ============================================================================
            // Đối soát ngân hàng Partner (Phase 7)
            // ============================================================================
            modelBuilder.Entity<PartnerBankImportBatch>(e =>
            {
                e.ToTable("PartnerBankImportBatches");
                e.Property(x => x.FileName).HasMaxLength(260).IsRequired();
                e.Property(x => x.AccountIdentifier).HasMaxLength(100).IsRequired();
                e.HasIndex(x => x.AccountIdentifier)
                    .HasDatabaseName("IX_PartnerBankImportBatches_Account");
            });

            modelBuilder.Entity<PartnerBankTransaction>(e =>
            {
                e.ToTable("PartnerBankTransactions");
                e.Property(x => x.Amount).HasPrecision(18, 2);
                e.Property(x => x.AccountIdentifier).HasMaxLength(100).IsRequired();
                e.Property(x => x.BankReference).HasMaxLength(100);
                e.Property(x => x.Description).HasMaxLength(1000);
                e.Property(x => x.Counterparty).HasMaxLength(500);
                e.Property(x => x.Fingerprint).HasMaxLength(64).IsRequired();
                e.Property(x => x.MatchMethod).HasMaxLength(30);
                e.Property(x => x.MatchReason).HasMaxLength(500);
                e.Property(x => x.RejectionReason).HasMaxLength(500);

                // Chống import trùng: cùng tài khoản + cùng fingerprint chỉ một bản ghi.
                e.HasIndex(x => new { x.AccountIdentifier, x.Fingerprint })
                    .IsUnique()
                    .HasDatabaseName("UX_PartnerBankTransactions_Account_Fingerprint");
                e.HasIndex(x => x.Status)
                    .HasDatabaseName("IX_PartnerBankTransactions_Status");
                e.HasIndex(x => x.TransactionDate)
                    .HasDatabaseName("IX_PartnerBankTransactions_TransactionDate");
                e.HasIndex(x => x.PartnerPaymentId)
                    .HasDatabaseName("IX_PartnerBankTransactions_PartnerPaymentId");
                e.HasIndex(x => x.ImportBatchId)
                    .HasDatabaseName("IX_PartnerBankTransactions_ImportBatchId");

                e.HasOne(x => x.ImportBatch).WithMany().HasForeignKey(x => x.ImportBatchId)
                    .OnDelete(DeleteBehavior.Restrict);
                e.HasOne(x => x.Partner).WithMany().HasForeignKey(x => x.PartnerId)
                    .OnDelete(DeleteBehavior.Restrict);
                e.HasOne(x => x.PartnerPayment).WithMany().HasForeignKey(x => x.PartnerPaymentId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // ============================================================================
            // Email thông báo Partner (Phase 8 — outbox)
            // ============================================================================
            modelBuilder.Entity<PartnerEmailNotification>(e =>
            {
                e.ToTable("PartnerEmailNotifications");
                e.Property(x => x.EventType).HasMaxLength(50).IsRequired();
                e.Property(x => x.EntityType).HasMaxLength(50).IsRequired();
                e.Property(x => x.IdempotencyKey).HasMaxLength(120).IsRequired();
                e.Property(x => x.RecipientEmail).HasMaxLength(256);
                e.Property(x => x.Subject).HasMaxLength(500).IsRequired();
                e.Property(x => x.LastError).HasMaxLength(500);

                // Chống tạo notification trùng cho cùng một sự kiện nghiệp vụ.
                e.HasIndex(x => x.IdempotencyKey)
                    .IsUnique()
                    .HasDatabaseName("UX_PartnerEmailNotifications_IdempotencyKey");
                e.HasIndex(x => new { x.Status, x.NextAttemptAt })
                    .HasDatabaseName("IX_PartnerEmailNotifications_Status_NextAttempt");
                e.HasIndex(x => x.PartnerId)
                    .HasDatabaseName("IX_PartnerEmailNotifications_PartnerId");
                e.HasIndex(x => x.EntityType)
                    .HasDatabaseName("IX_PartnerEmailNotifications_EntityType");

                e.HasOne(x => x.Partner).WithMany().HasForeignKey(x => x.PartnerId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<PartnerEmailNotificationAttempt>(e =>
            {
                e.ToTable("PartnerEmailNotificationAttempts");
                e.Property(x => x.Error).HasMaxLength(500);

                e.HasIndex(x => x.NotificationId)
                    .HasDatabaseName("IX_PartnerEmailNotificationAttempts_NotificationId");

                e.HasOne(x => x.Notification).WithMany(n => n.Attempts)
                    .HasForeignKey(x => x.NotificationId).OnDelete(DeleteBehavior.Cascade);
            });

            // ============================================================================
            // Phòng ban / DepartmentAssignment (G0 — Tổ chức)
            // Department chỉ là thuộc tính tổ chức, KHÔNG cấp quyền.
            // ============================================================================
            modelBuilder.Entity<Department>(e =>
            {
                e.ToTable("Departments");
                e.Property(x => x.Code).HasMaxLength(50).IsRequired();
                e.Property(x => x.Name).HasMaxLength(100).IsRequired();
                e.Property(x => x.Description).HasMaxLength(500);

                e.HasIndex(x => x.Code).IsUnique();
            });

            modelBuilder.Entity<DepartmentAssignment>(e =>
            {
                e.ToTable("DepartmentAssignments");

                // Tối đa 1 phòng ban đang active cho mỗi (nhân viên, phòng ban)
                e.HasIndex(x => new { x.CustomerId, x.DepartmentId })
                    .IsUnique()
                    .HasFilter("[AssignedTo] IS NULL")
                    .HasDatabaseName("UX_DepartmentAssignments_Active");

                // Tối đa 1 phòng ban chính đang active mỗi nhân viên
                e.HasIndex(x => x.CustomerId)
                    .IsUnique()
                    .HasFilter("[IsPrimary] = 1 AND [AssignedTo] IS NULL")
                    .HasDatabaseName("UX_DepartmentAssignments_Primary");

                e.HasIndex(x => x.DepartmentId);
                e.HasIndex(x => x.AssignedTo);

                e.HasOne(x => x.Customer)
                 .WithMany()
                 .HasForeignKey(x => x.CustomerId)
                 .OnDelete(DeleteBehavior.Restrict);

                e.HasOne(x => x.Department)
                 .WithMany(x => x.Assignments)
                 .HasForeignKey(x => x.DepartmentId)
                 .OnDelete(DeleteBehavior.Restrict);
            });

            // Seed danh mục phòng ban khởi điểm — KHÔNG gán nhân viên (chờ mapping từ chủ dự án)
            modelBuilder.Entity<Department>().HasData(
                new Department { Id = 1, Code = DepartmentCodes.Management, Name = "Ban quản lý", IsActive = true, IsSystem = true, CreatedTime = new DateTime(2026, 1, 1) },
                new Department { Id = 2, Code = DepartmentCodes.Business, Name = "Kinh doanh", IsActive = true, IsSystem = true, CreatedTime = new DateTime(2026, 1, 1) },
                new Department { Id = 3, Code = DepartmentCodes.Warehouse, Name = "Kho vận", IsActive = true, IsSystem = true, CreatedTime = new DateTime(2026, 1, 1) },
                new Department { Id = 4, Code = DepartmentCodes.Finance, Name = "Tài chính – Kế toán", IsActive = true, IsSystem = true, CreatedTime = new DateTime(2026, 1, 1) },
                new Department { Id = 5, Code = DepartmentCodes.HR, Name = "Nhân sự – Hành chính", IsActive = true, IsSystem = true, CreatedTime = new DateTime(2026, 1, 1) }
            );
        }
    }
}
