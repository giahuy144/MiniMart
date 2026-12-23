namespace InventoryService.Models;

public class StockBatch
{
    public int Id { get; set; }
    public string BatchCode { get; set; } = string.Empty;
    public int ProductId { get; set; }
    public DateTimeOffset? ManufactureDate { get; set; }
    public DateTimeOffset? ExpiryDate { get; set; }
    public int InitialQuantity { get; set; }
    public int RemainingQuantity { get; set; }
    public decimal CostPrice { get; set; }
    public int DiscountPercent { get; set; }
    public StockBatchStatus Status { get; set; } = StockBatchStatus.NORMAL;
    public string Supplier { get; set; } = string.Empty;
    public DateTimeOffset ReceivedAt { get; set; } = DateTimeOffset.UtcNow;
}
