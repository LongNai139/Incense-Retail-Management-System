using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using SV22T1080045.Shop.Abstractions.Interfaces;
using SV22T1080045.Shop.Abstractions.Models.Warehouse;
using SV22T1080045.Shop.DomainModels.Warehouse;
using System.Data;

namespace SV22T1080045.Shop.DataLayers.Implements
{
    public class DebtExceptionDAL : IDebtExceptionDAL
    {
        private readonly ShopDbContext _context;

        public DebtExceptionDAL(ShopDbContext context)
        {
            _context = context;
        }

        // Dùng connection của EF context + ambient transaction (nếu service đã BeginTransaction)
        // để đọc/ghi tham gia cùng transaction — tránh "fake transaction" giữa EF và Dapper.
        // KHÔNG dispose connection: do EF context quản lý, đóng khi context dispose cuối request.
        private SqlConnection GetOpenConnection()
        {
            var conn = (SqlConnection)_context.Database.GetDbConnection();
            if (conn.State != ConnectionState.Open)
                conn.Open();
            return conn;
        }

        private IDbTransaction? AmbientTx => _context.Database.CurrentTransaction?.GetDbTransaction();

        public DebtException? GetById(int id)
        {
            var conn = GetOpenConnection();
            return conn.QueryFirstOrDefault<DebtException>(
                "SELECT * FROM DebtExceptions WHERE Id = @Id",
                new { Id = id }, transaction: AmbientTx);
        }

        public List<DebtException> GetByOrderId(int orderId)
        {
            var conn = GetOpenConnection();
            return conn.Query<DebtException>(
                "SELECT * FROM DebtExceptions WHERE OrderId = @OrderId ORDER BY DetectedAt DESC",
                new { OrderId = orderId }, transaction: AmbientTx).ToList();
        }

        public List<DebtException> GetActiveByOrderId(int orderId)
        {
            var conn = GetOpenConnection();
            return conn.Query<DebtException>(
                "SELECT * FROM DebtExceptions WHERE OrderId = @OrderId AND Status IN ('Pending', 'Reviewed') ORDER BY DetectedAt DESC",
                new { OrderId = orderId }, transaction: AmbientTx).ToList();
        }

        private const string ListItemSelect = @"
            SELECT e.Id, e.OrderId, e.ExceptionType, e.OrderCode, e.TotalAmount, e.DiscountAmount,
                   e.FinalAmount, e.VoucherId, e.VoucherCode, e.Description, e.DetectedAt, e.Status,
                   e.ReviewedBy, e.ReviewedAt, e.ResolutionNotes, e.CreatedTime,
                   o.ShippingName, o.ShippingPhone,
                   o.Status AS OrderStatus, o.PaymentStatus AS OrderPaymentStatus,
                   rv.CustomerName AS ReviewedByName
            FROM DebtExceptions e
            LEFT JOIN Orders o ON e.OrderId = o.Id
            LEFT JOIN Customers rv ON e.ReviewedBy = rv.Id";

        public DebtExceptionListItem? GetListItemById(int id)
        {
            var conn = GetOpenConnection();
            return conn.QueryFirstOrDefault<DebtExceptionListItem>(
                $"{ListItemSelect} WHERE e.Id = @Id", new { Id = id }, transaction: AmbientTx);
        }

        public List<DebtExceptionListItem> GetExceptionPage(int page, int pageSize, out int totalCount, string? status = null, string? exceptionType = null)
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 200);

            const string where =
                "WHERE (@Status IS NULL OR x.Status = @Status) AND (@ExceptionType IS NULL OR x.ExceptionType = @ExceptionType)";
            var parameters = new { Status = status, ExceptionType = exceptionType };

            var conn = GetOpenConnection();
            totalCount = conn.ExecuteScalar<int>(
                $"SELECT COUNT(1) FROM ({ListItemSelect}) x {where}", parameters, transaction: AmbientTx);

            return conn.Query<DebtExceptionListItem>(
                $"SELECT * FROM ({ListItemSelect}) x {where} " +
                "ORDER BY x.DetectedAt DESC OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY",
                new
                {
                    Status = status,
                    ExceptionType = exceptionType,
                    Offset = (page - 1) * pageSize,
                    PageSize = pageSize
                }, transaction: AmbientTx).ToList();
        }

        public int Add(DebtException exception)
        {
            var conn = GetOpenConnection();
            return conn.ExecuteScalar<int>(@"
                INSERT INTO DebtExceptions
                    (OrderId, ExceptionType, OrderCode, TotalAmount, DiscountAmount, FinalAmount,
                     VoucherId, VoucherCode, Description, DetectedAt, Status, CreatedTime, UpdatedTime)
                VALUES
                    (@OrderId, @ExceptionType, @OrderCode, @TotalAmount, @DiscountAmount, @FinalAmount,
                     @VoucherId, @VoucherCode, @Description, @DetectedAt, @Status, @CreatedTime, @UpdatedTime);
                SELECT CAST(SCOPE_IDENTITY() AS int);", exception, transaction: AmbientTx);
        }

        public bool Update(DebtException exception)
        {
            var conn = GetOpenConnection();
            return conn.Execute(@"
                UPDATE DebtExceptions SET
                    Status = @Status,
                    ReviewedBy = @ReviewedBy,
                    ReviewedAt = @ReviewedAt,
                    ResolutionNotes = @ResolutionNotes,
                    UpdatedTime = @UpdatedTime
                WHERE Id = @Id AND RowVersion = @RowVersion", exception, transaction: AmbientTx) > 0;
        }

        public bool ExistsActiveException(int orderId, string exceptionType)
        {
            var conn = GetOpenConnection();
            return conn.ExecuteScalar<int>(
                "SELECT COUNT(1) FROM DebtExceptions WHERE OrderId = @OrderId AND ExceptionType = @ExceptionType AND Status IN ('Pending', 'Reviewed')",
                new { OrderId = orderId, ExceptionType = exceptionType }, transaction: AmbientTx) > 0;
        }
    }
}
