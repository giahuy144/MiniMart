using System.ComponentModel.DataAnnotations;
using InventoryService.Models;

namespace InventoryService.DTOs;

public class StockDto
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string Barcode { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public int MinStockLevel { get; set; }
    public bool IsLowStock { get; set; }
    public DateTime LastUpdated { get; set; }
}

public class DeductStockItemDto
{
    public int ProductId { get; set; }
    public int Quantity { get; set; }
}

public class DeductStockRequestDto
{
    [Required]
    public string OrderId { get; set; } = string.Empty;

    [Required]
    public List<DeductStockItemDto> Items { get; set; } = new();

    public string PerformedBy { get; set; } = "OrderService";
}

public class RollbackStockRequestDto
{
    [Required]
    public string OrderId { get; set; } = string.Empty;

    [Required]
    public List<DeductStockItemDto> Items { get; set; } = new();

    public string Reason { get; set; } = "Order Cancelled / Flow Failed";
}

public class CreateImportReceiptDetailDto
{
    [Required]
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string Barcode { get; set; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int Quantity { get; set; }

    [Range(0, double.MaxValue)]
    public decimal ImportPrice { get; set; }

    public string? BatchCode { get; set; }
    public DateTimeOffset? ManufactureDate { get; set; }
    public DateTimeOffset? ExpiryDate { get; set; }
}

public class CreateImportReceiptDto
{
    public int? SupplierId { get; set; }
    public string SupplierName { get; set; } = string.Empty;
    public string CreatedBy { get; set; } = "Thủ Kho";
    public string Note { get; set; } = string.Empty;

    [Required]
    public List<CreateImportReceiptDetailDto> Items { get; set; } = new();
}

public class UpdateStockRequestDto
{
    [Range(0, int.MaxValue)]
    public int MinStockLevel { get; set; }
}

public class AdjustStockRequestDto
{
    [Range(0, int.MaxValue)]
    public int Quantity { get; set; }
    [Required]
    public string Reason { get; set; } = string.Empty;
    public string PerformedBy { get; set; } = "Stockkeeper";
}

/// <summary>Payload for receiving a new product batch.</summary>
public sealed record ReceiveStockBatchRequest
{
    [Range(1, int.MaxValue)]
    public int ProductId { get; init; }

    [MaxLength(80)]
    public string? BatchCode { get; init; }

    [Range(1, int.MaxValue)]
    public int Quantity { get; init; }

    [Range(0, double.MaxValue)]
    public decimal CostPrice { get; init; }

    public DateTimeOffset? ManufactureDate { get; init; }

    [Required]
    public DateTimeOffset? ExpiryDate { get; init; }

    public int MinStockLevel { get; init; } = 10;

    [MaxLength(200)]
    public string Supplier { get; init; } = string.Empty;
    public string ReferenceCode { get; init; } = string.Empty;
    public string Note { get; init; } = string.Empty;
}

/// <summary>Payload for disposing damaged or expired stock from a specific batch.</summary>
public sealed record DisposeStockRequest
{
    [Range(1, int.MaxValue)]
    public int BatchId { get; init; }

    [Range(1, int.MaxValue)]
    public int Quantity { get; init; }

    [Required, MaxLength(500)]
    public required string Reason { get; init; }
    public string ReferenceCode { get; init; } = string.Empty;
}

/// <summary>Request to create a pending disposal record for a batch quantity.</summary>
public sealed record CreateDisposalRecordRequest
{
    [Range(1, int.MaxValue)]
    public int BatchId { get; init; }

    [Range(1, int.MaxValue)]
    public int Quantity { get; init; }

    [Required, MaxLength(500)]
    public required string Reason { get; init; }
}

/// <summary>Reason and optional reference for disposing all remaining units in a batch.</summary>
public sealed record DisposeBatchRequest
{
    [Required, MaxLength(500)]
    public required string Reason { get; init; }

    [MaxLength(80)]
    public string? ReferenceCode { get; init; }
}

/// <summary>Optional reference for returning all remaining units to a supplier.</summary>
public sealed record ReturnSupplierRequest
{
    [MaxLength(80)]
    public string? ReferenceCode { get; init; }

    [MaxLength(500)]
    public string Reason { get; init; } = "Trả nhà cung cấp";
}

/// <summary>Payload for reconciling counted stock with the recorded quantity.</summary>
public sealed record ReconcileStockRequest
{
    [Range(1, int.MaxValue)]
    public int ProductId { get; init; }

    [Range(0, int.MaxValue)]
    public int ActualQuantity { get; init; }

    [Required, MaxLength(500)]
    public required string Reason { get; init; }
    public string PerformedBy { get; init; } = "Stockkeeper";
}

/// <summary>Product inventory totals and low-stock status.</summary>
public sealed record InventoryItemResponse(
    int ProductId,
    int TotalQuantity,
    int MinStockLevel,
    bool IsLowStock,
    DateTime UpdatedAt);

/// <summary>Inventory batch data returned by batch and expiry endpoints.</summary>
public sealed record StockBatchResponse(
    int Id,
    string BatchCode,
    int ProductId,
    DateTimeOffset? ManufactureDate,
    DateTimeOffset? ExpiryDate,
    int InitialQuantity,
    int RemainingQuantity,
    decimal CostPrice,
    int DiscountPercent,
    StockBatchStatus Status,
    string Supplier,
    DateTimeOffset ReceivedAt);

/// <summary>Inventory deductions allocated to batches using FEFO.</summary>
public sealed record DeductStockResponse(
    int AppliedDiscountPercent,
    IReadOnlyList<DeductStockAllocationResponse> Allocations);

/// <summary>Quantity consumed from one batch during a sale.</summary>
public sealed record DeductStockAllocationResponse(
    int ProductId,
    int BatchId,
    string BatchCode,
    int Quantity,
    int AppliedDiscountPercent);

/// <summary>Result of disposing remaining inventory from a batch.</summary>
public sealed record BatchDispositionResponse(
    int BatchId,
    int Quantity,
    decimal Amount,
    string Status);

/// <summary>Disposal-loss total for the requested period.</summary>
public sealed record DisposalLossReportResponse(
    DateTimeOffset? From,
    DateTimeOffset? To,
    decimal TotalLoss);

/// <summary>Disposal or supplier-return record with its batch code.</summary>
public sealed record DisposalRecordResponse(
    int Id,
    string RecordCode,
    int BatchId,
    string BatchCode,
    int ProductId,
    DisposalRecordType Type,
    int Quantity,
    decimal CostPrice,
    decimal LossAmount,
    string Reason,
    string CreatedBy,
    string ApprovedBy,
    DisposalRecordStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ApprovedAt);

public class ImportReceiptDto
{
    public int Id { get; set; }
    public string ReceiptNumber { get; set; } = string.Empty;
    public int? SupplierId { get; set; }
    public string SupplierName { get; set; } = string.Empty;
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime CreatedDate { get; set; }
    public decimal TotalAmount { get; set; }
    public string Status { get; set; } = string.Empty;
    public string Note { get; set; } = string.Empty;
    public List<ImportReceiptDetailDto> Details { get; set; } = new();
}

public class ImportReceiptDetailDto
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal ImportPrice { get; set; }
}

/// <summary>Thông tin tồn kho và ưu đãi cận date tối thiểu dành cho giao diện khách hàng.</summary>
public sealed record PublicProductAvailabilityResponse(
    int ProductId,
    int AvailableQuantity,
    bool InStock,
    int DiscountPercent,
    int DiscountQuantity,
    DateTimeOffset? EarliestExpiryDate);