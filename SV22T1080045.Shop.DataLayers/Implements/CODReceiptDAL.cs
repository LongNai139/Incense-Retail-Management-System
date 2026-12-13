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
    public class CODReceiptDAL : ICODReceiptDAL
    {
        private readonly ShopDbContext _context;

        public CODReceiptDAL(ShopDbContext context)
        {
            _context = context;
        }

        // Dùng connection của EF context + ambient transaction (nếu service đã BeginTransaction)
        // để mọi đọc/ghi tham gia cùng transaction — tránh "fake transaction" giữa EF và Dapper.
        // LƯU Ý: KHÔNG dispose connection trả về — đó là connection do EF context quản lý;
        // dispose sẽ xóa ConnectionString và làm hỏng các thao tác EF sau đó trong cùng request.
        // Connection được EF đóng khi context bị dispose cuối request.
        private SqlConnection GetOpenConnection()
        {
            var conn = (SqlConnection)_context.Database.GetDbConnection();
            if (conn.State != ConnectionState.Open)
                conn.Open();
            return conn;
        }

        private IDbTransaction? AmbientTx => _context.Database.CurrentTransaction?.GetDbTransaction();

        public CODReceipt? GetById(int id)
        {
            var conn = GetOpenConnection();
            string sql = "SELECT * FROM CODReceipts WHERE Id = @Id";
            return conn.QueryFirstOrDefault<CODReceipt>(sql, new { Id = id }, transaction: AmbientTx);
        }

        public List<CODReceipt> GetByOrderId(int orderId)
        {
            var conn = GetOpenConnection();
            string sql = "SELECT * FROM CODReceipts WHERE OrderId = @OrderId ORDER BY CreatedTime DESC";
            return conn.Query<CODReceipt>(sql, new { OrderId = orderId }, transaction: AmbientTx).ToList();
        }

        private const string ListItemSelect = @"
            SELECT r.Id, r.OrderId, r.ReceiptCode, r.Amount, r.PaymentMethod, r.Status,
                   r.Reference, r.Description, r.CollectedBy, r.CollectedAt,
                   r.VerifiedBy, r.VerifiedAt, r.RejectedBy, r.RejectedAt, r.RejectionReason,
                   r.VoidedBy, r.VoidedAt, r.VoidReason, r.IdempotencyKey, r.CreatedTime,
                   o.ShippingName, o.ShippingPhone, o.FinalAmount AS OrderFinalAmount,
                   o.Status AS OrderStatus, o.PaymentStatus AS OrderPaymentStatus,
                   cb.CustomerName AS CollectedByName, vb.CustomerName AS VerifiedByName,
                   (SELECT ISNULL(SUM(x.Amount), 0) FROM CODReceipts x
                     WHERE x.OrderId = r.OrderId AND x.Status = 'Verified' AND x.Id <> r.Id)
                       AS VerifiedTotalExcludingThis
            FROM CODReceipts r
            LEFT JOIN Orders o ON r.OrderId = o.Id
            LEFT JOIN Customers cb ON r.CollectedBy = cb.Id
            LEFT JOIN Customers vb ON r.VerifiedBy = vb.Id";

        public CODReceiptListItem? GetListItemById(int id)
        {
            var conn = GetOpenConnection();
            return conn.QueryFirstOrDefault<CODReceiptListItem>(
                $"{ListItemSelect} WHERE r.Id = @Id", new { Id = id }, transaction: AmbientTx);
        }

        public List<CODReceiptListItem> GetRecentListItems(int take, string? status = null)
        {
            var conn = GetOpenConnection();
            var sql = ListItemSelect.Replace("SELECT r.Id", "SELECT TOP (@Take) r.Id", StringComparison.Ordinal);
            return conn.Query<CODReceiptListItem>(
                $"{sql} WHERE (@Status IS NULL OR r.Status = @Status) ORDER BY r.CreatedTime DESC",
                new { Take = take, Status = status }, transaction: AmbientTx).ToList();
        }

        public CODReceipt? GetByOrderIdAndIdempotencyKey(int orderId, string idempotencyKey)
        {
            var conn = GetOpenConnection();
            string sql = "SELECT * FROM CODReceipts WHERE OrderId = @OrderId AND IdempotencyKey = @IdempotencyKey";
            return conn.QueryFirstOrDefault<CODReceipt>(sql, new { OrderId = orderId, IdempotencyKey = idempotencyKey }, transaction: AmbientTx);
        }

        public decimal GetVerifiedTotalByOrderId(int orderId)
        {
            var conn = GetOpenConnection();
            string sql = "SELECT ISNULL(SUM(Amount), 0) FROM CODReceipts WHERE OrderId = @OrderId AND Status = 'Verified'";
            return conn.QuerySingle<decimal>(sql, new { OrderId = orderId }, transaction: AmbientTx);
        }

        public int Add(CODReceipt receipt)
        {
            var conn = GetOpenConnection();
            // OUTPUT INSERTED.Id: lấy Id trong cùng statement — SCOPE_IDENTITY()
            // trả NULL khi INSERT chạy trong ambient transaction của EF.
            string sql = @"INSERT INTO CODReceipts 
                (OrderId, ReceiptCode, Amount, PaymentMethod, Status, Reference, Description, 
                 CollectedBy, CollectedAt, IdempotencyKey, CreatedTime, UpdatedTime, RowVersion)
                OUTPUT INSERTED.Id
                VALUES 
                (@OrderId, @ReceiptCode, @Amount, @PaymentMethod, @Status, @Reference, @Description,
                 @CollectedBy, @CollectedAt, @IdempotencyKey, @CreatedTime, @UpdatedTime, DEFAULT)";
            
            var parameters = new
            {
                receipt.OrderId,
                receipt.ReceiptCode,
                receipt.Amount,
                receipt.PaymentMethod,
                receipt.Status,
                receipt.Reference,
                receipt.Description,
                receipt.CollectedBy,
                receipt.CollectedAt,
                receipt.IdempotencyKey,
                receipt.CreatedTime,
                receipt.UpdatedTime
            };
            
            return conn.QuerySingle<int>(sql, parameters, transaction: AmbientTx);
        }

        public bool Update(CODReceipt receipt)
        {
            var conn = GetOpenConnection();
            string sql = @"UPDATE CODReceipts SET 
                Status = @Status, 
                VerifiedBy = @VerifiedBy, 
                VerifiedAt = @VerifiedAt,
                RejectedBy = @RejectedBy,
                RejectedAt = @RejectedAt,
                RejectionReason = @RejectionReason,
                VoidedBy = @VoidedBy,
                VoidedAt = @VoidedAt,
                VoidReason = @VoidReason,
                UpdatedTime = @UpdatedTime
                WHERE Id = @Id AND RowVersion = @RowVersion";
            
            var parameters = new
            {
                receipt.Status,
                receipt.VerifiedBy,
                receipt.VerifiedAt,
                receipt.RejectedBy,
                receipt.RejectedAt,
                receipt.RejectionReason,
                receipt.VoidedBy,
                receipt.VoidedAt,
                receipt.VoidReason,
                receipt.UpdatedTime,
                receipt.Id,
                receipt.RowVersion
            };
            
            int rowsAffected = conn.Execute(sql, parameters, transaction: AmbientTx);
            return rowsAffected > 0;
        }

        public bool ExistsByIdempotencyKey(int orderId, string idempotencyKey, int? excludeId = null)
        {
            var conn = GetOpenConnection();
            string sql = excludeId.HasValue
                ? "SELECT COUNT(1) FROM CODReceipts WHERE OrderId = @OrderId AND IdempotencyKey = @IdempotencyKey AND Id <> @ExcludeId"
                : "SELECT COUNT(1) FROM CODReceipts WHERE OrderId = @OrderId AND IdempotencyKey = @IdempotencyKey";

            var parameters = new DynamicParameters();
            parameters.Add("OrderId", orderId);
            parameters.Add("IdempotencyKey", idempotencyKey);
            if (excludeId.HasValue)
            {
                parameters.Add("ExcludeId", excludeId.Value);
            }

            return conn.ExecuteScalar<int>(sql, parameters, transaction: AmbientTx) > 0;
        }
    }
}
