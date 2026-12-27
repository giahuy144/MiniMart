using InventoryService.DTOs;
using InventoryService.Models;

namespace InventoryService.Services;

public interface IInventoryService
{
    Task InitializeLegacyBalancesAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<InventoryItemResponse>> GetItemsAsync(CancellationToken cancellationToken);
    Task<InventoryItemResponse?> GetItemAsync(int productId, CancellationToken cancellationToken);
    Task<IReadOnlyList<InventoryItemResponse>> GetLowStockAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<StockBatchResponse>> GetBatchesAsync(int? productId, CancellationToken cancellationToken);
    Task<IReadOnlyList<StockBatchResponse>> GetExpiringBatchesAsync(int days, CancellationToken cancellationToken);
    Task<StockBatchResponse> ReceiveBatchAsync(ReceiveStockBatchRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<StockBatchResponse>> ReceiveBatchesAsync(
        IReadOnlyCollection<ReceiveStockBatchRequest> requests,
        CancellationToken cancellationToken);
    Task<DeductStockResponse> DeductAsync(DeductStockRequestDto request, CancellationToken cancellationToken);
    Task RollbackAsync(RollbackStockRequestDto request, CancellationToken cancellationToken);
    Task<DisposalRecordResponse> CreateDisposalRecordAsync(
        int batchId,
        int quantity,
        DisposalRecordType type,
        string reason,
        string createdBy,
        string? referenceCode,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<DisposalRecordResponse>> GetDisposalRecordsAsync(
        string? status,
        DateTimeOffset? from,
        DateTimeOffset? to,
        CancellationToken cancellationToken);
    Task<DisposalRecordResponse> ApproveDisposalRecordAsync(
        int recordId,
        string approvedBy,
        CancellationToken cancellationToken);
    Task<DisposalRecordResponse> DisposeBatchAsync(
        int batchId,
        string reason,
        string createdBy,
        string? referenceCode,
        CancellationToken cancellationToken);
    Task<DisposalRecordResponse> ReturnToSupplierAsync(
        int batchId,
        string reason,
        string createdBy,
        string? referenceCode,
        CancellationToken cancellationToken);
    Task<decimal> GetDisposalLossAsync(
        DateTimeOffset? from,
        DateTimeOffset? to,
        CancellationToken cancellationToken);
    Task<InventoryItemResponse> ReconcileAsync(ReconcileStockRequest request, CancellationToken cancellationToken);

    Task<IReadOnlyList<PublicProductAvailabilityResponse>> GetPublicAvailabilityAsync(
    CancellationToken cancellationToken);
}
