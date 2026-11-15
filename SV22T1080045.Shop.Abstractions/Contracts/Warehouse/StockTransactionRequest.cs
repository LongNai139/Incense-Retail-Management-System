using SV22T1080045.Shop.DomainModels.Warehouse;

namespace SV22T1080045.Shop.Abstractions.Contracts.Warehouse;

public class StockTransactionRequest
{
    public int ProductId { get; set; }
    public int Quantity { get; set; }
    public string TransactionType { get; set; } = StockTransactionTypes.Import;
    public decimal UnitPrice { get; set; }
    public string? ReferenceNumber { get; set; }
    public string? Reason { get; set; }
    public DateTime TransactionDate { get; set; }
    public int? CreatedBy { get; set; }
}

public class ReimportStockRequest
{
    public int OrderId { get; set; }
    public int OrderDetailId { get; set; }
    public int Quantity { get; set; }
    public string? Reason { get; set; }
    public DateTime TransactionDate { get; set; }
    public int? CreatedBy { get; set; }
}


