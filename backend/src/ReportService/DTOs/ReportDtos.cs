namespace ReportService.DTOs;

/// <summary>
/// Bao bọc dữ liệu báo cáo kèm cảnh báo, cờ kết quả một phần và mốc thời gian UTC.
/// </summary>
public class ReportResult<T>
{
    public T Data { get; set; } = default!;
    public List<string> Warnings { get; set; } = new();
    public bool IsPartial { get; set; }
    public DateTime GeneratedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
}

/// <summary>
/// Tham số truy vấn dùng chung cho các endpoint báo cáo.
/// </summary>
public class ReportQueryDto
{
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public string GroupBy { get; set; } = "day";
    public int Top { get; set; } = 20;
    public int? CategoryId { get; set; }
    public bool? LowStockOnly { get; set; }
    public string? Search { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public int TransactionPage { get; set; } = 1;
    public int TransactionPageSize { get; set; } = 20;
}

public class RevenueReportDto
{
    public int TotalOrderCount { get; set; }
    public decimal TotalGrossAmount { get; set; }
    public decimal TotalDiscountAmount { get; set; }
    public decimal TotalRevenue { get; set; }
    public decimal? DisposalLossAmount { get; set; }
    public decimal AverageOrderValue { get; set; }
    public decimal? EstimatedProfit { get; set; }
    public List<RevenuePeriodItemDto> Items { get; set; } = new();
}

public sealed class DisposalLossReportSourceDto
{
    public decimal TotalLoss { get; set; }
}

public class RevenuePeriodItemDto
{
    public string Period { get; set; } = string.Empty;
    public int OrderCount { get; set; }
    public decimal GrossAmount { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal Revenue { get; set; }
}

public class BestSellingReportDto
{
    public List<BestSellingProductDto> Items { get; set; } = new();
    public List<CategorySalesSummaryDto> CategorySummaries { get; set; } = new();
}

public class BestSellingProductDto
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public int? CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public int QuantitySold { get; set; }
    public decimal Revenue { get; set; }
}

public class CategorySalesSummaryDto
{
    public int? CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public int QuantitySold { get; set; }
    public decimal Revenue { get; set; }
}

public class InventoryReportDto
{
    public string StatusNote { get; set; } = "Tồn kho là trạng thái tại thời điểm truy vấn.";
    public int StockPage { get; set; }
    public int StockPageSize { get; set; }
    public int StockTotalItems { get; set; }
    public int LowStockItemsCount { get; set; }
    public List<StockItemReportDto> Stocks { get; set; } = new();
    public int TransactionPage { get; set; }
    public int TransactionPageSize { get; set; }
    public int TransactionTotalItems { get; set; }
    public List<StockTransactionReportDto> Transactions { get; set; } = new();
}

public class StockItemReportDto
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string Barcode { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public int MinStockLevel { get; set; }
    public bool IsLowStock { get; set; }
    public DateTime LastUpdated { get; set; }
}

public class StockTransactionReportDto
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string TransactionType { get; set; } = string.Empty;
    public int QuantityChange { get; set; }
    public int QuantityBefore { get; set; }
    public int QuantityAfter { get; set; }
    public string ReferenceId { get; set; } = string.Empty;
    public string Note { get; set; } = string.Empty;
    public string CreatedBy { get; set; } = string.Empty;
    public DateTime CreatedDate { get; set; }
}

public class PromotionReportDto
{
    public int TotalUsageCount { get; set; }
    public int TotalRefundedCount { get; set; }
    public decimal TotalDiscountAmount { get; set; }
    public int TotalOrderCount { get; set; }
    public List<PromotionStatItemDto> Items { get; set; } = new();
}

public class PromotionStatItemDto
{
    public int PromotionId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int UsageCount { get; set; }
    public int RefundedCount { get; set; }
    public decimal TotalDiscount { get; set; }
    public int OrderCount { get; set; }
}

public class CustomerReportDto
{
    public int ActiveBuyingCustomers { get; set; }
    public int TotalMemberOrders { get; set; }
    public int WalkInOrderCount { get; set; }
    public decimal PurchaseFrequency { get; set; }
    public decimal AverageOrderValue { get; set; }
    public decimal TotalPaid { get; set; }
    public List<CustomerTierSummaryDto> TierBreakdown { get; set; } = new();
    public List<CustomerPurchaseItemDto> TopCustomers { get; set; } = new();
}

public class CustomerTierSummaryDto
{
    public string Tier { get; set; } = string.Empty;
    public int BuyingCustomerCount { get; set; }
    public int OrderCount { get; set; }
    public decimal TotalPaid { get; set; }
    public int TotalRegisteredActive { get; set; }
    public int TotalRegisteredInactive { get; set; }
}

public class CustomerPurchaseItemDto
{
    public int CustomerId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Tier { get; set; } = string.Empty;
    public int OrderCount { get; set; }
    public decimal TotalPaid { get; set; }
}

public class ReportHistoryDto
{
    public long Id { get; set; }
    public string ReportType { get; set; } = string.Empty;
    public string ParametersJson { get; set; } = string.Empty;
    public string CreatedByUserId { get; set; } = string.Empty;
    public string CreatedByName { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public bool IsExport { get; set; }
    public string Status { get; set; } = string.Empty;
    public int? RowCount { get; set; }
}
