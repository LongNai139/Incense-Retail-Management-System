using System.ComponentModel.DataAnnotations.Schema;

namespace SV22T1080045.Shop.DomainModels.Warehouse
{
    public class StockTransaction
    {
        public int Id { get; set; }
        public int ProductId { get; set; }
        public string? ProductName { get; set; } // Product name from join
        
        public int Quantity { get; set; } // Magnitude; inventory direction follows TransactionType
        public string TransactionType { get; set; } = StockTransactionTypes.Import; // Import, Export, Restock, Reimport, Adjustment
        
        public decimal UnitPrice { get; set; }
        public decimal TotalAmount => Quantity * UnitPrice;
        
        public string? ReferenceNumber { get; set; } // Order ID, invoice number, etc.
        public int? RelatedOrderDetailId { get; set; } // Source order line for a customer re-import
        public string? Reason { get; set; }
        
        public DateTime TransactionDate { get; set; }
        public DateTime CreatedTime { get; set; }
        
        public int? CreatedBy { get; set; }
        [NotMapped]
        public string? CreatedByName { get; set; } // Tên nhân viên từ join Customers
        
        public bool IsDeleted { get; set; }
    }
    
    public enum StockTransactionType
    {
        Import = 1,      // Nhập kho mới
        Export = 2,     // Xuất kho bán hàng
        Restock = 3,     // Tái nhập kho
        Return = 4,      // Trả hàng
        Adjustment = 5   // Điều chỉnh tồn kho
    }

    /// <summary>
    /// Mã loại giao dịch kho lưu trong StockTransactions.TransactionType (string).
    /// </summary>
    public static class StockTransactionTypes
    {
        public const string Import = "Import";
        public const string Export = "Export";
        public const string Restock = "Restock";
        public const string Reimport = "Reimport";
        public const string Return = "Return";
        public const string Adjustment = "Adjustment";
    }
}
