using InventoryService.Data;
using InventoryService.DTOs;
using InventoryService.Models;
using InventoryService.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace InventoryService.Tests;

public class InventoryBatchServiceTests
{
    private static InventoryDbContext CreateDbContext(string name) =>
        new(new DbContextOptionsBuilder<InventoryDbContext>().UseInMemoryDatabase(name).Options);

    [Fact]
    public async Task DeductAsync_ConsumesNearestUnexpiredBatchesFirst()
    {
        await using var context = CreateDbContext(nameof(DeductAsync_ConsumesNearestUnexpiredBatchesFirst));
        context.InventoryItems.Add(new InventoryItem { ProductId = 1, TotalQuantity = 15, MinStockLevel = 2 });
        var firstToExpire = new StockBatch
        {
            BatchCode = "MILK-A",
            ProductId = 1,
            RemainingQuantity = 5,
            ExpiryDate = DateTimeOffset.UtcNow.AddDays(2)
        };
        var laterExpiry = new StockBatch
        {
            BatchCode = "MILK-B",
            ProductId = 1,
            RemainingQuantity = 10,
            ExpiryDate = DateTimeOffset.UtcNow.AddDays(10)
        };
        context.StockBatches.AddRange(firstToExpire, laterExpiry);
        await context.SaveChangesAsync();

        var service = new InventoryService.Services.InventoryService(context);
        var result = await service.DeductAsync(new DeductStockRequestDto
        {
            OrderId = "ORD-FEFO-1",
            Items = new List<DeductStockItemDto> { new() { ProductId = 1, Quantity = 7 } }
        }, CancellationToken.None);

        Assert.Equal(0, firstToExpire.RemainingQuantity);
        Assert.Equal(8, laterExpiry.RemainingQuantity);
        Assert.Equal(8, (await context.InventoryItems.SingleAsync()).TotalQuantity);
        Assert.Equal(50, result.AppliedDiscountPercent);
        Assert.Equal(new[] { 50, 20 }, result.Allocations.Select(a => a.AppliedDiscountPercent));
        Assert.Equal(2, await context.StockTransactions.CountAsync(
            t => t.Type == StockTransactionType.SALE_FEFO && t.BatchId != null));
    }

    [Fact]
    public async Task DeductAsync_RejectsExpiredStockWithoutPartiallyDeductingOtherProducts()
    {
        await using var context = CreateDbContext(nameof(DeductAsync_RejectsExpiredStockWithoutPartiallyDeductingOtherProducts));
        context.InventoryItems.AddRange(
            new InventoryItem { ProductId = 1, TotalQuantity = 4 },
            new InventoryItem { ProductId = 2, TotalQuantity = 3 });
        context.StockBatches.AddRange(
            new StockBatch
            {
                BatchCode = "GOOD",
                ProductId = 1,
                RemainingQuantity = 4,
                ExpiryDate = DateTimeOffset.UtcNow.AddDays(1)
            },
            new StockBatch
            {
                BatchCode = "EXPIRED",
                ProductId = 2,
                RemainingQuantity = 3,
                ExpiryDate = DateTimeOffset.UtcNow.AddDays(-1)
            });
        await context.SaveChangesAsync();

        var service = new InventoryService.Services.InventoryService(context);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.DeductAsync(new DeductStockRequestDto
            {
                OrderId = "ORD-FEFO-2",
                Items = new List<DeductStockItemDto>
                {
                    new() { ProductId = 1, Quantity = 2 },
                    new() { ProductId = 2, Quantity = 1 }
                }
            }, CancellationToken.None));

        Assert.Contains("còn hạn", error.Message);
        Assert.Equal(4, (await context.StockBatches.SingleAsync(b => b.ProductId == 1)).RemainingQuantity);
        Assert.Empty(await context.StockTransactions.ToListAsync());
    }

    [Fact]
    public async Task ReceiveBatchAsync_GeneratesCodeAndAppliesNearExpiryDiscount()
    {
        await using var context = CreateDbContext(nameof(ReceiveBatchAsync_GeneratesCodeAndAppliesNearExpiryDiscount));
        var service = new InventoryService.Services.InventoryService(context);

        var batch = await service.ReceiveBatchAsync(new ReceiveStockBatchRequest
        {
            ProductId = 3,
            Quantity = 12,
            CostPrice = 8000,
            ManufactureDate = DateTimeOffset.UtcNow.AddDays(-20),
            ExpiryDate = DateTimeOffset.UtcNow.AddDays(5),
            Supplier = "NCC thực phẩm"
        }, CancellationToken.None);

        Assert.Matches(@"^LO-\d{8}-\d{3}$", batch.BatchCode);
        Assert.Equal(12, batch.InitialQuantity);
        Assert.Equal(50, batch.DiscountPercent);
        Assert.Equal(StockBatchStatus.NEAR_EXPIRY_50, batch.Status);
        Assert.Equal(12, (await context.InventoryItems.SingleAsync()).TotalQuantity);
    }

    [Fact]
    public async Task DisposeBatchAsync_RecordsLossAndExcludesExpiredQuantity()
    {
        await using var context = CreateDbContext(nameof(DisposeBatchAsync_RecordsLossAndExcludesExpiredQuantity));
        context.InventoryItems.Add(new InventoryItem { ProductId = 4, TotalQuantity = 0 });
        var batch = new StockBatch
        {
            ProductId = 4,
            BatchCode = "EXPIRED-MILK",
            InitialQuantity = 6,
            RemainingQuantity = 6,
            CostPrice = 1250,
            ExpiryDate = DateTimeOffset.UtcNow.AddDays(-1)
        };
        context.StockBatches.Add(batch);
        await context.SaveChangesAsync();

        var service = new InventoryService.Services.InventoryService(context);
        var result = await service.DisposeBatchAsync(
            batchId: batch.Id,
            reason: "Hết hạn",
            createdBy: "test",
            referenceCode: "DSP-1",
            cancellationToken: CancellationToken.None);

        // Trước khi duyệt: biên bản ở trạng thái PENDING, lô hàng và tồn kho chưa bị trừ
        Assert.Equal(DisposalRecordStatus.PENDING, result.Status);
        Assert.Equal(6, result.Quantity);
        Assert.Equal(7500m, result.LossAmount);
        Assert.Equal(StockBatchStatus.NORMAL, batch.Status);
        Assert.Equal(6, batch.RemainingQuantity);
        Assert.Equal(0, (await context.InventoryItems.SingleAsync()).TotalQuantity); // lô đã hết hạn nên không tính vào tồn kho khả dụng
        Assert.Equal(0m, await service.GetDisposalLossAsync(null, null, CancellationToken.None));

        // Sau khi Admin duyệt: lô hàng chuyển sang DISPOSED, tồn kho về 0 và ghi nhận lỗ
        var approved = await service.ApproveDisposalRecordAsync(result.Id, "admin", CancellationToken.None);
        var loss = await service.GetDisposalLossAsync(null, null, CancellationToken.None);

        Assert.Equal(DisposalRecordStatus.APPROVED, approved.Status);
        Assert.Equal(6, approved.Quantity);
        Assert.Equal(7500m, approved.LossAmount);
        Assert.Equal(StockBatchStatus.DISPOSED, batch.Status);
        Assert.Equal(0, batch.RemainingQuantity);
        Assert.Equal(0, (await context.InventoryItems.SingleAsync()).TotalQuantity);
        Assert.Equal(7500m, loss);
        Assert.Equal(StockTransactionType.DISPOSAL, (await context.StockTransactions.SingleAsync()).Type);
    }

    [Fact]
    public async Task ReturnToSupplierAsync_RecordsRecoveredAmountWithoutDisposalLoss()
    {
        await using var context = CreateDbContext(nameof(ReturnToSupplierAsync_RecordsRecoveredAmountWithoutDisposalLoss));
        context.InventoryItems.Add(new InventoryItem { ProductId = 5, TotalQuantity = 4 });
        var batch = new StockBatch
        {
            ProductId = 5,
            BatchCode = "RETURN-MILK",
            InitialQuantity = 4,
            RemainingQuantity = 4,
            CostPrice = 2500,
            ExpiryDate = DateTimeOffset.UtcNow.AddDays(10)
        };
        context.StockBatches.Add(batch);
        await context.SaveChangesAsync();

        var service = new InventoryService.Services.InventoryService(context);
        var result = await service.ReturnToSupplierAsync(
            batchId: batch.Id,
            reason: "Trả nhà cung cấp",
            createdBy: "test",
            referenceCode: "RTN-1",
            cancellationToken: CancellationToken.None);

        // Trước khi duyệt: biên bản ở trạng thái PENDING, lô hàng và tồn kho chưa bị trừ
        Assert.Equal(DisposalRecordStatus.PENDING, result.Status);
        Assert.Equal(4, result.Quantity);
        Assert.Equal(2500m, result.CostPrice);
        Assert.Equal(0m, result.LossAmount);
        Assert.Equal(StockBatchStatus.NORMAL, batch.Status);
        Assert.Equal(4, batch.RemainingQuantity);
        Assert.Equal(4, (await context.InventoryItems.SingleAsync()).TotalQuantity);

        // Sau khi Admin duyệt: lô chuyển RETURNED_TO_SUPPLIER, không tính lỗ (LossAmount = 0)
        // Lưu ý: DisposalRecord chưa có cột riêng cho số tiền thu hồi, chỉ tính được qua Quantity * CostPrice
        var approved = await service.ApproveDisposalRecordAsync(result.Id, "admin", CancellationToken.None);
        var loss = await service.GetDisposalLossAsync(null, null, CancellationToken.None);

        Assert.Equal(DisposalRecordStatus.APPROVED, approved.Status);
        Assert.Equal(0m, approved.LossAmount);
        Assert.Equal(10000m, approved.Quantity * approved.CostPrice);
        Assert.Equal(StockBatchStatus.RETURNED_TO_SUPPLIER, batch.Status);
        Assert.Equal(0, batch.RemainingQuantity);
        Assert.Equal(0, (await context.InventoryItems.SingleAsync()).TotalQuantity);
        Assert.Equal(0m, loss);
        Assert.Equal(StockTransactionType.RETURN_SUPPLIER, (await context.StockTransactions.SingleAsync()).Type);
    }
}
