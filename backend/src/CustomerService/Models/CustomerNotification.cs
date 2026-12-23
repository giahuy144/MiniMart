namespace CustomerService.Models;

public class CustomerNotification
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public int BatchId { get; set; }
    public int ProductId { get; set; }
    public string BatchCode { get; set; } = string.Empty;
    public DateTimeOffset ExpiryDate { get; set; }
    public decimal DiscountPercent { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public bool IsRead { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
