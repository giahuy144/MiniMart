namespace InventoryService.Models;

public class DisposalRecord
{
    public int Id { get; set; }
    public string RecordCode { get; set; } = string.Empty;
    public int BatchId { get; set; }
    public int ProductId { get; set; }
    public DisposalRecordType Type { get; set; }
    public int Quantity { get; set; }
    public decimal CostPrice { get; set; }
    public decimal LossAmount { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string CreatedBy { get; set; } = string.Empty;
    public string ApprovedBy { get; set; } = string.Empty;
    public DisposalRecordStatus Status { get; set; } = DisposalRecordStatus.PENDING;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ApprovedAt { get; set; }
}

public enum DisposalRecordType
{
    DISPOSAL,
    RETURN_SUPPLIER
}

public enum DisposalRecordStatus
{
    PENDING,
    APPROVED
}
