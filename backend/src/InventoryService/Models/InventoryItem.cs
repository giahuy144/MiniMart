namespace InventoryService.Models;

public class InventoryItem
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public int TotalQuantity { get; set; }
    public int MinStockLevel { get; set; } = 10;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
