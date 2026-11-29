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

        // Warehouse management tables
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


        public DbSet<Role> Roles { get; set; }
        public DbSet<Permission> Permissions { get; set; }
        public DbSet<RolePermission> RolePermissions { get; set; }
        public DbSet<Group> Groups { get; set; }
        public DbSet<RoleGroup> RoleGroups { get; set; }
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
            modelBuilder.Entity<OrderDetail>()
                .HasIndex(od => od.OrderId)
                .HasDatabaseName("IX_OrderDetails_OrderId");
            modelBuilder.Entity<Product>().Property(p => p.ImportPrice).HasColumnType("decimal(18,2)");
            modelBuilder.Entity<Product>().Property(p => p.SalePrice).HasColumnType("decimal(18,2)");
            modelBuilder.Entity<Product>().Property(p => p.DiscountPercent).HasColumnType("decimal(5,2)");
            modelBuilder.Entity<Product>().Property(p => p.OriginalPrice).HasColumnType("decimal(18,2)");
            modelBuilder.Entity<Product>().Property(p => p.PriceAfterDiscount).HasColumnType("decimal(18,2)");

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

            // Customer index optimization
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
                    CreatedTime = System.DateTime.Now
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
            // Permission System Configuration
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

            // RolePermissions (Many-to-Many)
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

            // Groups
            modelBuilder.Entity<Group>(e =>
            {
                e.ToTable("Groups");
                e.Property(x => x.Name).HasMaxLength(100).IsRequired();
                e.Property(x => x.Description).HasMaxLength(500);

                e.HasIndex(x => x.Name).IsUnique();
            });

            // RoleGroups (Many-to-Many)
            modelBuilder.Entity<RoleGroup>(e =>
            {
                e.ToTable("RoleGroups");
                e.HasKey(x => new { x.GroupId, x.RoleId });

                e.HasOne(x => x.Group)
                 .WithMany(x => x.RoleGroups)
                 .HasForeignKey(x => x.GroupId)
                 .OnDelete(DeleteBehavior.Cascade);

                e.HasOne(x => x.Role)
                 .WithMany(x => x.RoleGroups)
                 .HasForeignKey(x => x.RoleId)
                 .OnDelete(DeleteBehavior.Cascade);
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

            // OrderActionLogs — audit hành động quản trị trên đơn (legacy workflow)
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

            // Update Customer to support new FKs
            modelBuilder.Entity<Customer>()
                .HasIndex(x => x.RoleId);

            modelBuilder.Entity<Customer>()
                .HasIndex(x => x.GroupId);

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
