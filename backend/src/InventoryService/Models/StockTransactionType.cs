namespace InventoryService.Models;

public enum StockTransactionType
{
    IMPORT,
    SALE_FEFO,
    DISPOSAL,
    RETURN_SUPPLIER,
    ADJUSTMENT
}

public enum StockBatchStatus
{
    NORMAL,
    NEAR_EXPIRY_20,
    NEAR_EXPIRY_50,
    EXPIRED,
    RETURNED_TO_SUPPLIER,
    DISPOSED
}
