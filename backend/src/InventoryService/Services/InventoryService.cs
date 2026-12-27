using System.Data;
using InventoryService.Data;
using InventoryService.DTOs;
using InventoryService.Models;
using Microsoft.EntityFrameworkCore;
using System.Net.Http.Json;

namespace InventoryService.Services;

public sealed class InventoryService : IInventoryService
{
    private readonly InventoryDbContext _context;
    private readonly IHttpClientFactory? _httpClientFactory;
    private readonly ILogger<InventoryService>? _logger;

    public InventoryService(
        InventoryDbContext context,
        IHttpClientFactory? httpClientFactory = null,
        ILogger<InventoryService>? logger = null)
    {
        _context = context;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task InitializeLegacyBalancesAsync(CancellationToken cancellationToken)
    {
        var stocks = await _context.Stocks.ToListAsync(cancellationToken);
        var openingBatches = new List<StockBatch>();
        foreach (var stock in stocks)
        {
            var item = await _context.InventoryItems
                .FirstOrDefaultAsync(i => i.ProductId == stock.ProductId, cancellationToken);

            if (item is null)
            {
                item = new InventoryItem
                {
                    ProductId = stock.ProductId,
                    TotalQuantity = stock.Quantity,
                    MinStockLevel = stock.MinStockLevel,
                    UpdatedAt = stock.LastUpdated
                };
                _context.InventoryItems.Add(item);
            }

            var hasBatches = await _context.StockBatches.AnyAsync(
                b => b.ProductId == stock.ProductId, cancellationToken);
            if (!hasBatches && stock.Quantity > 0)
            {
                var batch = new StockBatch
                {
                    BatchCode = $"OPENING-{stock.ProductId}",
                    ProductId = stock.ProductId,
                    InitialQuantity = stock.Quantity,
                    RemainingQuantity = stock.Quantity,
                    CostPrice = 0,
                    ReceivedAt = new DateTimeOffset(
                        DateTime.SpecifyKind(stock.LastUpdated, DateTimeKind.Utc))
                };
                UpdateBatchExpiryStatus(batch);
                openingBatches.Add(batch);
                _context.StockBatches.Add(batch);
            }
        }

        await _context.SaveChangesAsync(cancellationToken);
        foreach (var item in await _context.InventoryItems.ToListAsync(cancellationToken))
        {
            await RefreshAvailableQuantityAsync(item, cancellationToken);
            await SyncLegacyStockAsync(item, cancellationToken);
        }
        await _context.SaveChangesAsync(cancellationToken);
        foreach (var batch in openingBatches)
        {
            AddTransaction(
                batch.ProductId,
                batch.Id,
                StockTransactionType.IMPORT,
                batch.RemainingQuantity,
                batch.BatchCode,
                "Mở số dư từ dữ liệu tồn kho trước khi quản lý theo lô.",
                "Import",
                0,
                batch.RemainingQuantity,
                "System");
        }

        if (openingBatches.Count > 0)
            await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<InventoryItemResponse>> GetItemsAsync(CancellationToken cancellationToken)
    {
        var items = await _context.InventoryItems
            .OrderBy(i => i.ProductId)
            .ToListAsync(cancellationToken);
        foreach (var item in items)
        {
            await RefreshAvailableQuantityAsync(item, cancellationToken);
            await SyncLegacyStockAsync(item, cancellationToken);
        }
        await _context.SaveChangesAsync(cancellationToken);
        return items.Select(ToResponse).ToList();
    }

    public async Task<InventoryItemResponse?> GetItemAsync(int productId, CancellationToken cancellationToken)
    {
        var item = await _context.InventoryItems
            .FirstOrDefaultAsync(i => i.ProductId == productId, cancellationToken);
        if (item is null)
            return null;
        await RefreshAvailableQuantityAsync(item, cancellationToken);
        await SyncLegacyStockAsync(item, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        return ToResponse(item);
    }

    public async Task<IReadOnlyList<InventoryItemResponse>> GetLowStockAsync(CancellationToken cancellationToken)
    {
        var items = await _context.InventoryItems
            .OrderBy(i => i.TotalQuantity)
            .ToListAsync(cancellationToken);
        foreach (var item in items)
        {
            await RefreshAvailableQuantityAsync(item, cancellationToken);
            await SyncLegacyStockAsync(item, cancellationToken);
        }
        items = items.Where(i => i.TotalQuantity <= i.MinStockLevel)
            .OrderBy(i => i.TotalQuantity)
            .ToList();
        await _context.SaveChangesAsync(cancellationToken);
        return items.Select(ToResponse).ToList();
    }

    public async Task<IReadOnlyList<StockBatchResponse>> GetBatchesAsync(
        int? productId,
        CancellationToken cancellationToken)
    {
        var query = _context.StockBatches.AsQueryable();
        if (productId.HasValue)
            query = query.Where(b => b.ProductId == productId.Value);

        var batches = await query
            .OrderBy(b => b.ProductId)
            .ThenBy(b => b.ExpiryDate == null)
            .ThenBy(b => b.ExpiryDate)
            .ThenBy(b => b.ReceivedAt)
            .ToListAsync(cancellationToken);
        var changed = false;
        foreach (var batch in batches)
            changed |= UpdateBatchExpiryStatus(batch);
        if (changed)
            await _context.SaveChangesAsync(cancellationToken);
        return batches.Select(ToResponse).ToList();
    }

    public async Task<IReadOnlyList<StockBatchResponse>> GetExpiringBatchesAsync(
        int days,
        CancellationToken cancellationToken)
    {
        if (days < 0 || days > 3650)
            throw new ArgumentOutOfRangeException(nameof(days), "Số ngày phải nằm trong khoảng 0 đến 3650.");

        var today = BusinessToday();
        var through = today.AddDays(days);
        var batches = await _context.StockBatches
            .Where(b => b.RemainingQuantity > 0 && b.ExpiryDate.HasValue)
            .OrderBy(b => b.ExpiryDate)
            .ThenBy(b => b.ProductId)
            .ToListAsync(cancellationToken);
        batches = batches
            .Where(b => b.ExpiryDate!.Value.Date >= today && b.ExpiryDate.Value.Date <= through)
            .ToList();
        foreach (var batch in batches)
            UpdateBatchExpiryStatus(batch);
        await _context.SaveChangesAsync(cancellationToken);
        await PublishUrgentExpiryOffersAsync(
            batches.Where(batch => batch.DiscountPercent == 50).ToList(),
            cancellationToken);
        return batches.Select(ToResponse).ToList();
    }

    private async Task PublishUrgentExpiryOffersAsync(
        IReadOnlyCollection<StockBatch> batches,
        CancellationToken cancellationToken)
    {
        if (batches.Count == 0 || _httpClientFactory is null)
            return;

        var client = _httpClientFactory.CreateClient("CustomerService");
        foreach (var batch in batches)
        {
            try
            {
                using var response = await client.PostAsJsonAsync(
                    "/api/customers/notifications/expiry-offers",
                    new
                    {
                        batch.Id,
                        batch.ProductId,
                        batch.BatchCode,
                        ExpiryDate = batch.ExpiryDate,
                        DiscountPercent = batch.DiscountPercent,
                        Title = $"Ưu đãi cận date: lô {batch.BatchCode}",
                        Message = $"Lô {batch.BatchCode} của sản phẩm #{batch.ProductId} còn tối đa 7 ngày sử dụng và đang giảm {batch.DiscountPercent}%."
                    },
                    cancellationToken);

                if (!response.IsSuccessStatusCode)
                {
                    _logger?.LogWarning(
                        "Không gửi được thông báo ưu đãi lô {BatchId} đến CustomerService. HTTP {StatusCode}.",
                        batch.Id,
                        (int)response.StatusCode);
                }
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                _logger?.LogWarning(
                    ex,
                    "Không gửi được thông báo ưu đãi lô {BatchId} đến CustomerService.",
                    batch.Id);
            }
        }
    }

    public async Task<StockBatchResponse> ReceiveBatchAsync(
        ReceiveStockBatchRequest request,
        CancellationToken cancellationToken)
    {
        var batches = await ReceiveBatchesAsync(new[] { request }, cancellationToken);
        return batches[0];
    }

    public async Task<IReadOnlyList<StockBatchResponse>> ReceiveBatchesAsync(
        IReadOnlyCollection<ReceiveStockBatchRequest> requests,
        CancellationToken cancellationToken)
    {
        if (requests.Count == 0)
            throw new ArgumentException("Cần có ít nhất một lô hàng.");
        foreach (var request in requests)
            ValidateBatchRequest(request);

        await using var transaction = await BeginTransactionAsync(cancellationToken);
        var reservedCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var preparedRequests = new List<ReceiveStockBatchRequest>(requests.Count);
        foreach (var request in requests)
        {
            var code = string.IsNullOrWhiteSpace(request.BatchCode)
                ? await GenerateBatchCodeAsync(reservedCodes, cancellationToken)
                : request.BatchCode.Trim();
            preparedRequests.Add(request with { BatchCode = code });
            reservedCodes.Add(code);
        }

        var normalizedCodes = preparedRequests.Select(r => r.BatchCode!.Trim()).ToList();
        if (normalizedCodes.Distinct(StringComparer.OrdinalIgnoreCase).Count() != normalizedCodes.Count)
            throw new ArgumentException("BatchCode trong cùng yêu cầu không được trùng nhau.");

        foreach (var request in preparedRequests)
        {
            if (await _context.StockBatches.AnyAsync(
                    b => b.BatchCode == request.BatchCode, cancellationToken))
                throw new InvalidOperationException($"Mã lô '{request.BatchCode}' đã tồn tại.");
        }

        var created = new List<(InventoryItem Item, StockBatch Batch, ReceiveStockBatchRequest Request, int Before)>();
        foreach (var request in preparedRequests)
        {
            var item = await GetOrCreateInventoryItemAsync(
                request.ProductId, request.MinStockLevel, cancellationToken);
            await RefreshAvailableQuantityAsync(item, cancellationToken);
            var before = item.TotalQuantity;
            var batch = new StockBatch
            {
                BatchCode = request.BatchCode!,
                ProductId = request.ProductId,
                ManufactureDate = request.ManufactureDate,
                ExpiryDate = request.ExpiryDate,
                InitialQuantity = request.Quantity,
                RemainingQuantity = request.Quantity,
                CostPrice = request.CostPrice,
                Supplier = request.Supplier?.Trim() ?? string.Empty,
                ReceivedAt = DateTimeOffset.UtcNow
            };
            UpdateBatchExpiryStatus(batch);
            _context.StockBatches.Add(batch);
            if (IsAvailable(batch))
                item.TotalQuantity += request.Quantity;
            item.UpdatedAt = DateTime.UtcNow;
            created.Add((item, batch, request, before));
        }

        foreach (var item in created.Select(c => c.Item).DistinctBy(i => i.ProductId))
            await SyncLegacyStockAsync(item, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);

        foreach (var entry in created)
        {
            AddTransaction(
                entry.Request.ProductId,
                entry.Batch.Id,
                StockTransactionType.IMPORT,
                entry.Request.Quantity,
                entry.Request.ReferenceCode,
                entry.Request.Note,
                "Import",
                entry.Before,
                IsAvailable(entry.Batch) ? entry.Before + entry.Request.Quantity : entry.Before,
                unitCost: entry.Request.CostPrice);
        }

        await _context.SaveChangesAsync(cancellationToken);
        await CommitTransactionAsync(transaction, cancellationToken);
        return created.Select(c => ToResponse(c.Batch)).ToList();
    }

    public async Task<DeductStockResponse> DeductAsync(
        DeductStockRequestDto request,
        CancellationToken cancellationToken)
    {
        ValidateItems(request.Items, requireUniqueProducts: true);
        if (string.IsNullOrWhiteSpace(request.OrderId))
            throw new ArgumentException("OrderId không được để trống.");
        await using var transaction = await BeginTransactionAsync(cancellationToken);
        var existingSales = await _context.StockTransactions
            .Where(t => t.ReferenceCode == request.OrderId && t.Type == StockTransactionType.SALE_FEFO)
            .OrderBy(t => t.Id)
            .ToListAsync(cancellationToken);
        if (existingSales.Count > 0)
        {
            await CommitTransactionAsync(transaction, cancellationToken);
            var existingAllocations = new List<DeductStockAllocationResponse>();
            foreach (var sale in existingSales)
            {
                if (!sale.BatchId.HasValue)
                    continue;
                var batch = await _context.StockBatches.FirstOrDefaultAsync(
                    b => b.Id == sale.BatchId.Value, cancellationToken);
                if (batch is not null)
                    existingAllocations.Add(new DeductStockAllocationResponse(
                        sale.ProductId,
                        batch.Id,
                        batch.BatchCode,
                        -sale.QuantityChange,
                        sale.AppliedDiscountPercent));
            }
            return new DeductStockResponse(
                existingAllocations.Count == 0 ? 0 : existingAllocations.Max(a => a.AppliedDiscountPercent),
                existingAllocations);
        }

        var allocations = new List<(InventoryItem Item, StockBatch Batch, int Quantity, int DiscountPercent)>();
        var itemsByProduct = new Dictionary<int, InventoryItem>();

        foreach (var requestItem in request.Items)
        {
            var item = await _context.InventoryItems
                .FirstOrDefaultAsync(i => i.ProductId == requestItem.ProductId, cancellationToken);
            if (item is null)
                throw new InvalidOperationException($"Sản phẩm #{requestItem.ProductId} chưa có dữ liệu tồn kho.");

            await RefreshAvailableQuantityAsync(item, cancellationToken);
            var batches = await _context.StockBatches
                .Where(b => b.ProductId == requestItem.ProductId && b.RemainingQuantity > 0)
                .OrderBy(b => b.ExpiryDate == null)
                .ThenBy(b => b.ExpiryDate)
                .ThenBy(b => b.ReceivedAt)
                .ThenBy(b => b.Id)
                .ToListAsync(cancellationToken);
            foreach (var batch in batches)
                UpdateBatchExpiryStatus(batch);
            batches = batches.Where(IsAvailable).ToList();

            var available = batches.Sum(b => b.RemainingQuantity);
            if (available < requestItem.Quantity)
                throw new InvalidOperationException(
                    $"Sản phẩm #{requestItem.ProductId} chỉ còn {available} sản phẩm còn hạn, không đủ số lượng yêu cầu ({requestItem.Quantity}).");

            itemsByProduct.Add(requestItem.ProductId, item);
            var remaining = requestItem.Quantity;
            foreach (var batch in batches)
            {
                var quantity = Math.Min(remaining, batch.RemainingQuantity);
                if (quantity == 0)
                    continue;
                allocations.Add((item, batch, quantity, batch.DiscountPercent));
                remaining -= quantity;
                if (remaining == 0)
                    break;
            }
        }

        foreach (var allocation in allocations)
        {
            var before = allocation.Item.TotalQuantity;
            allocation.Batch.RemainingQuantity -= allocation.Quantity;
            allocation.Item.TotalQuantity -= allocation.Quantity;
            allocation.Item.UpdatedAt = DateTime.UtcNow;
            AddTransaction(
                allocation.Item.ProductId,
                allocation.Batch.Id,
                StockTransactionType.SALE_FEFO,
                -allocation.Quantity,
                request.OrderId,
                $"Trừ kho FEFO cho đơn hàng #{request.OrderId}",
                "Sale",
                before,
                allocation.Item.TotalQuantity,
                request.PerformedBy,
                allocation.Batch.CostPrice,
                allocation.DiscountPercent);
        }

        foreach (var item in itemsByProduct.Values)
            await SyncLegacyStockAsync(item, cancellationToken);

        await _context.SaveChangesAsync(cancellationToken);
        await CommitTransactionAsync(transaction, cancellationToken);
        var responseAllocations = allocations.Select(a => new DeductStockAllocationResponse(
            a.Item.ProductId,
            a.Batch.Id,
            a.Batch.BatchCode,
            a.Quantity,
            a.DiscountPercent)).ToList();
        return new DeductStockResponse(
            responseAllocations.Count == 0 ? 0 : responseAllocations.Max(a => a.AppliedDiscountPercent),
            responseAllocations);
    }

    public async Task RollbackAsync(RollbackStockRequestDto request, CancellationToken cancellationToken)
    {
        ValidateItems(request.Items, requireUniqueProducts: false);
        if (string.IsNullOrWhiteSpace(request.OrderId))
            throw new ArgumentException("OrderId không được để trống.");
        await using var transaction = await BeginTransactionAsync(cancellationToken);

        var alreadyRolledBack = await _context.StockTransactions.AnyAsync(
            t => t.ReferenceCode == request.OrderId && t.TransactionType == "Rollback",
            cancellationToken);
        if (alreadyRolledBack)
        {
            await CommitTransactionAsync(transaction, cancellationToken);
            return;
        }

        var saleTransactions = await _context.StockTransactions
            .Where(t => t.ReferenceCode == request.OrderId && t.Type == StockTransactionType.SALE_FEFO)
            .OrderBy(t => t.Id)
            .ToListAsync(cancellationToken);
        var changedItems = new Dictionary<int, InventoryItem>();

        if (saleTransactions.Count > 0)
        {
            foreach (var sale in saleTransactions)
            {
                if (!sale.BatchId.HasValue)
                    continue;
                var batch = await _context.StockBatches.FirstOrDefaultAsync(
                    b => b.Id == sale.BatchId.Value, cancellationToken);
                var item = await _context.InventoryItems.FirstOrDefaultAsync(
                    i => i.ProductId == sale.ProductId, cancellationToken);
                if (batch is null || item is null)
                    throw new InvalidOperationException($"Không thể hoàn kho cho sản phẩm #{sale.ProductId}: thiếu lô hoặc tồn kho.");

                var restored = -sale.QuantityChange;
                await RefreshAvailableQuantityAsync(item, cancellationToken);
                var before = item.TotalQuantity;
                batch.RemainingQuantity += restored;
                UpdateBatchExpiryStatus(batch);
                item.TotalQuantity = before + (IsAvailable(batch) ? restored : 0);
                item.UpdatedAt = DateTime.UtcNow;
                AddTransaction(
                    item.ProductId,
                    batch.Id,
                    StockTransactionType.IMPORT,
                    restored,
                    request.OrderId,
                    $"Hoàn kho đơn hàng #{request.OrderId}. Lý do: {request.Reason}",
                    "Rollback",
                    before,
                    item.TotalQuantity,
                    "System",
                    batch.CostPrice,
                    batch.DiscountPercent);
                changedItems[item.ProductId] = item;
            }
        }
        else
        {
            foreach (var input in request.Items)
            {
                var item = await GetOrCreateInventoryItemAsync(input.ProductId, 10, cancellationToken);
                var batch = new StockBatch
                {
                    BatchCode = $"RB-{Guid.NewGuid():N}",
                    ProductId = input.ProductId,
                    InitialQuantity = input.Quantity,
                    RemainingQuantity = input.Quantity,
                    CostPrice = 0,
                    ReceivedAt = DateTimeOffset.UtcNow
                };
                UpdateBatchExpiryStatus(batch);
                _context.StockBatches.Add(batch);
                await RefreshAvailableQuantityAsync(item, cancellationToken);
                var before = item.TotalQuantity;
                item.TotalQuantity += input.Quantity;
                item.UpdatedAt = DateTime.UtcNow;
                await SyncLegacyStockAsync(item, cancellationToken);
                await _context.SaveChangesAsync(cancellationToken);
                AddTransaction(
                    item.ProductId,
                    batch.Id,
                    StockTransactionType.IMPORT,
                    input.Quantity,
                    request.OrderId,
                    $"Hoàn kho đơn hàng #{request.OrderId}. Lý do: {request.Reason}",
                    "Rollback",
                    before,
                    item.TotalQuantity,
                    "System");
                changedItems[item.ProductId] = item;
            }
        }

        foreach (var item in changedItems.Values)
            await SyncLegacyStockAsync(item, cancellationToken);

        await _context.SaveChangesAsync(cancellationToken);
        await CommitTransactionAsync(transaction, cancellationToken);
    }

    public async Task<DisposalRecordResponse> CreateDisposalRecordAsync(
        int batchId,
        int quantity,
        DisposalRecordType type,
        string reason,
        string createdBy,
        string? referenceCode,
        CancellationToken cancellationToken)
    {
        if (batchId <= 0 || quantity <= 0 || string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("BatchId, số lượng và lý do là bắt buộc.");

        await using var transaction = await BeginTransactionAsync(cancellationToken);
        var batch = await _context.StockBatches.FirstOrDefaultAsync(
            b => b.Id == batchId, cancellationToken);
        if (batch is null)
            throw new KeyNotFoundException($"Không tìm thấy lô hàng #{batchId}.");
        var record = await CreateDisposalRecordCoreAsync(
            batch, quantity, type, reason, createdBy, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        await CommitTransactionAsync(transaction, cancellationToken);
        return ToDisposalResponse(record, batch.BatchCode);
    }

    public async Task<IReadOnlyList<DisposalRecordResponse>> GetDisposalRecordsAsync(
        string? status,
        DateTimeOffset? from,
        DateTimeOffset? to,
        CancellationToken cancellationToken)
    {
        var query =
            from record in _context.DisposalRecords.AsNoTracking()
            join batch in _context.StockBatches.AsNoTracking()
                on record.BatchId equals batch.Id
            select new { Record = record, BatchCode = batch.BatchCode };

        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<DisposalRecordStatus>(status.Trim(), true, out var parsedStatus))
                throw new ArgumentException("Trạng thái phải là PENDING hoặc APPROVED.");
            query = query.Where(row => row.Record.Status == parsedStatus);
        }
        if (from.HasValue)
            query = query.Where(row => row.Record.CreatedAt >= from.Value);
        if (to.HasValue)
        {
            var toExclusive = to.Value.TimeOfDay == TimeSpan.Zero
                ? to.Value.AddDays(1)
                : to.Value.AddTicks(1);
            query = query.Where(row => row.Record.CreatedAt < toExclusive);
        }
        if (from.HasValue && to.HasValue && from.Value > to.Value)
            throw new ArgumentException("Ngày bắt đầu phải nhỏ hơn hoặc bằng ngày kết thúc.");

        var rows = await query
            .OrderByDescending(row => row.Record.CreatedAt)
            .ThenByDescending(row => row.Record.Id)
            .ToListAsync(cancellationToken);
        return rows.Select(row => ToDisposalResponse(row.Record, row.BatchCode)).ToList();
    }

    public async Task<DisposalRecordResponse> ApproveDisposalRecordAsync(
        int recordId,
        string approvedBy,
        CancellationToken cancellationToken)
    {
        if (recordId <= 0 || string.IsNullOrWhiteSpace(approvedBy))
            throw new ArgumentException("Mã biên bản và người duyệt là bắt buộc.");

        await using var transaction = await BeginTransactionAsync(cancellationToken);
        var record = await _context.DisposalRecords.FirstOrDefaultAsync(
            r => r.Id == recordId, cancellationToken);
        if (record is null)
            throw new KeyNotFoundException($"Không tìm thấy biên bản #{recordId}.");
        if (record.Status != DisposalRecordStatus.PENDING)
            throw new InvalidOperationException("Biên bản này đã được duyệt trước đó.");

        var batch = await _context.StockBatches.FirstOrDefaultAsync(
            b => b.Id == record.BatchId, cancellationToken);
        if (batch is null || batch.RemainingQuantity < record.Quantity)
            throw new InvalidOperationException("Số lượng lô hiện tại không đủ để duyệt biên bản.");
        var item = await _context.InventoryItems.FirstOrDefaultAsync(
            i => i.ProductId == record.ProductId, cancellationToken);
        if (item is null)
            throw new InvalidOperationException($"Không tìm thấy tồn kho cho sản phẩm #{record.ProductId}.");

        await RefreshAvailableQuantityAsync(item, cancellationToken);
        var before = item.TotalQuantity;
        batch.RemainingQuantity -= record.Quantity;
        var transactionType = record.Type == DisposalRecordType.DISPOSAL
            ? StockTransactionType.DISPOSAL
            : StockTransactionType.RETURN_SUPPLIER;
        var legacyType = record.Type == DisposalRecordType.DISPOSAL ? "Disposal" : "ReturnSupplier";

        if (batch.RemainingQuantity == 0)
        {
            batch.Status = record.Type == DisposalRecordType.DISPOSAL
                ? StockBatchStatus.DISPOSED
                : StockBatchStatus.RETURNED_TO_SUPPLIER;
            batch.DiscountPercent = 0;
        }
        else
        {
            UpdateBatchExpiryStatus(batch);
        }

        await RefreshAvailableQuantityAsync(item, cancellationToken);
        item.UpdatedAt = DateTime.UtcNow;
        AddTransaction(
            record.ProductId,
            batch.Id,
            transactionType,
            -record.Quantity,
            record.RecordCode,
            record.Reason,
            legacyType,
            before,
            item.TotalQuantity,
            record.CreatedBy,
            record.CostPrice);
        await SyncLegacyStockAsync(item, cancellationToken);

        record.Status = DisposalRecordStatus.APPROVED;
        record.ApprovedBy = approvedBy.Trim();
        record.ApprovedAt = DateTimeOffset.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
        await CommitTransactionAsync(transaction, cancellationToken);
        return ToDisposalResponse(record, batch.BatchCode);
    }

    public async Task<DisposalRecordResponse> DisposeBatchAsync(
        int batchId,
        string reason,
        string createdBy,
        string? referenceCode,
        CancellationToken cancellationToken)
    {
        var batch = await _context.StockBatches.FirstOrDefaultAsync(
            b => b.Id == batchId, cancellationToken);
        if (batch is null)
            throw new KeyNotFoundException($"Không tìm thấy lô hàng #{batchId}.");
        var pendingQuantity = await _context.DisposalRecords
            .Where(r => r.BatchId == batchId && r.Status == DisposalRecordStatus.PENDING)
            .SumAsync(r => (int?)r.Quantity, cancellationToken) ?? 0;
        var quantity = batch.RemainingQuantity - pendingQuantity;
        if (quantity <= 0)
            throw new InvalidOperationException("Lô hàng đã được lập biên bản chờ xử lý.");
        return await CreateDisposalRecordAsync(
            batchId,
            quantity,
            DisposalRecordType.DISPOSAL,
            reason,
            createdBy,
            referenceCode,
            cancellationToken);
    }

    public async Task<DisposalRecordResponse> ReturnToSupplierAsync(
        int batchId,
        string reason,
        string createdBy,
        string? referenceCode,
        CancellationToken cancellationToken)
    {
        if (batchId <= 0)
            throw new ArgumentException("BatchId không hợp lệ.");

        var batch = await _context.StockBatches.FirstOrDefaultAsync(
            b => b.Id == batchId, cancellationToken);
        if (batch is null)
            throw new KeyNotFoundException($"Không tìm thấy lô hàng #{batchId}.");
        var pendingQuantity = await _context.DisposalRecords
            .Where(r => r.BatchId == batchId && r.Status == DisposalRecordStatus.PENDING)
            .SumAsync(r => (int?)r.Quantity, cancellationToken) ?? 0;
        var quantity = batch.RemainingQuantity - pendingQuantity;
        if (quantity <= 0)
            throw new InvalidOperationException("Lô hàng đã được lập biên bản chờ xử lý.");
        return await CreateDisposalRecordAsync(
            batchId,
            quantity,
            DisposalRecordType.RETURN_SUPPLIER,
            reason,
            createdBy,
            referenceCode,
            cancellationToken);
    }

    public async Task<decimal> GetDisposalLossAsync(
        DateTimeOffset? from,
        DateTimeOffset? to,
        CancellationToken cancellationToken)
    {
        if (from.HasValue && to.HasValue && from.Value > to.Value)
            throw new ArgumentException("Ngày bắt đầu phải nhỏ hơn hoặc bằng ngày kết thúc.");

        var query = _context.DisposalRecords.AsNoTracking()
            .Where(record => record.Type == DisposalRecordType.DISPOSAL &&
                             record.Status == DisposalRecordStatus.APPROVED &&
                             record.ApprovedAt.HasValue);

        if (from.HasValue)
            query = query.Where(record => record.ApprovedAt >= from.Value);
        if (to.HasValue)
        {
            var toExclusive = to.Value.TimeOfDay == TimeSpan.Zero
                ? to.Value.AddDays(1)
                : to.Value.AddTicks(1);
            query = query.Where(record => record.ApprovedAt < toExclusive);
        }

        return await query.SumAsync(record => record.LossAmount, cancellationToken);
    }

    private async Task<DisposalRecord> CreateDisposalRecordCoreAsync(
        StockBatch batch,
        int quantity,
        DisposalRecordType type,
        string reason,
        string createdBy,
        CancellationToken cancellationToken)
    {
        if (batch.Id <= 0 || quantity <= 0 || string.IsNullOrWhiteSpace(reason) ||
            !Enum.IsDefined(type))
            throw new ArgumentException("Số lượng và lý do lập biên bản là bắt buộc.");

        var pendingQuantity = await _context.DisposalRecords
            .Where(record => record.BatchId == batch.Id &&
                            record.Status == DisposalRecordStatus.PENDING)
            .SumAsync(record => (int?)record.Quantity, cancellationToken) ?? 0;
        if (batch.RemainingQuantity - pendingQuantity < quantity)
            throw new InvalidOperationException(
                $"Lô '{batch.BatchCode}' không còn đủ số lượng chưa được lập biên bản.");

        var record = new DisposalRecord
        {
            RecordCode = await GenerateDisposalRecordCodeAsync(type, cancellationToken),
            BatchId = batch.Id,
            ProductId = batch.ProductId,
            Type = type,
            Quantity = quantity,
            CostPrice = batch.CostPrice,
            LossAmount = type == DisposalRecordType.DISPOSAL ? quantity * batch.CostPrice : 0m,
            Reason = reason.Trim(),
            CreatedBy = string.IsNullOrWhiteSpace(createdBy) ? "Thủ kho" : createdBy.Trim(),
            Status = DisposalRecordStatus.PENDING,
            CreatedAt = DateTimeOffset.UtcNow
        };
        _context.DisposalRecords.Add(record);
        return record;
    }

    private async Task<string> GenerateDisposalRecordCodeAsync(
        DisposalRecordType type,
        CancellationToken cancellationToken)
    {
        var prefix = $"{(type == DisposalRecordType.DISPOSAL ? "HUY" : "TRA")}-{BusinessToday():yyyyMMdd}-";
        var existing = await _context.DisposalRecords
            .Where(record => record.RecordCode.StartsWith(prefix))
            .Select(record => record.RecordCode)
            .ToListAsync(cancellationToken);
        var usedCodes = new HashSet<string>(existing, StringComparer.OrdinalIgnoreCase);
        for (var sequence = 1; sequence <= 9999; sequence++)
        {
            var candidate = $"{prefix}{sequence:00}";
            if (!usedCodes.Contains(candidate))
                return candidate;
        }

        throw new InvalidOperationException("Đã hết mã biên bản tự sinh trong ngày.");
    }

    private static DisposalRecordResponse ToDisposalResponse(DisposalRecord record, string batchCode) =>
        new(
            record.Id,
            record.RecordCode,
            record.BatchId,
            batchCode,
            record.ProductId,
            record.Type,
            record.Quantity,
            record.CostPrice,
            record.LossAmount,
            record.Reason,
            record.CreatedBy,
            record.ApprovedBy,
            record.Status,
            record.CreatedAt,
            record.ApprovedAt);

    public async Task<InventoryItemResponse> ReconcileAsync(
        ReconcileStockRequest request,
        CancellationToken cancellationToken)
    {
        if (request.ProductId <= 0 || request.ActualQuantity < 0 || string.IsNullOrWhiteSpace(request.Reason))
            throw new ArgumentException("ProductId, số lượng kiểm kê không âm và lý do là bắt buộc.");

        await using var transaction = await BeginTransactionAsync(cancellationToken);
        var item = await GetOrCreateInventoryItemAsync(request.ProductId, 10, cancellationToken);
        await RefreshAvailableQuantityAsync(item, cancellationToken);
        var difference = request.ActualQuantity - item.TotalQuantity;
        var before = item.TotalQuantity;

        if (difference > 0)
        {
            var batch = new StockBatch
            {
                BatchCode = $"ADJ-{Guid.NewGuid():N}",
                ProductId = item.ProductId,
                InitialQuantity = difference,
                RemainingQuantity = difference,
                CostPrice = 0,
                ReceivedAt = DateTimeOffset.UtcNow
            };
            UpdateBatchExpiryStatus(batch);
            _context.StockBatches.Add(batch);
            await _context.SaveChangesAsync(cancellationToken);
            AddTransaction(
                item.ProductId,
                batch.Id,
                StockTransactionType.ADJUSTMENT,
                difference,
                string.Empty,
                request.Reason.Trim(),
                "Adjust",
                before,
                request.ActualQuantity,
                request.PerformedBy);
        }
        else if (difference < 0)
        {
            var toRemove = -difference;
            var batches = await _context.StockBatches
                .Where(b => b.ProductId == item.ProductId && b.RemainingQuantity > 0)
                .OrderBy(b => b.ExpiryDate == null)
                .ThenBy(b => b.ExpiryDate)
                .ThenBy(b => b.ReceivedAt)
                .ThenBy(b => b.Id)
                .ToListAsync(cancellationToken);
            foreach (var batch in batches)
                UpdateBatchExpiryStatus(batch);
            batches = batches.Where(IsAvailable).ToList();
            if (batches.Sum(b => b.RemainingQuantity) < toRemove)
                throw new InvalidOperationException($"Số dư lô của sản phẩm #{item.ProductId} không khớp tổng tồn; cần đối soát dữ liệu trước khi kiểm kê.");

            var remaining = toRemove;
            foreach (var batch in batches)
            {
                var quantity = Math.Min(remaining, batch.RemainingQuantity);
                batch.RemainingQuantity -= quantity;
                AddTransaction(
                    item.ProductId,
                    batch.Id,
                    StockTransactionType.ADJUSTMENT,
                    -quantity,
                    string.Empty,
                    request.Reason.Trim(),
                    "Adjust",
                    item.TotalQuantity,
                    item.TotalQuantity - quantity,
                    request.PerformedBy);
                item.TotalQuantity -= quantity;
                remaining -= quantity;
                if (remaining == 0)
                    break;
            }
        }
        else
        {
            AddTransaction(
                item.ProductId,
                null,
                StockTransactionType.ADJUSTMENT,
                0,
                string.Empty,
                request.Reason.Trim(),
                "Adjust",
                before,
                before,
                request.PerformedBy);
        }

        item.TotalQuantity = request.ActualQuantity;
        item.UpdatedAt = DateTime.UtcNow;
        await RefreshAvailableQuantityAsync(item, cancellationToken);
        await SyncLegacyStockAsync(item, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        await CommitTransactionAsync(transaction, cancellationToken);
        return ToResponse(item);
    }

    private async Task<InventoryItem> GetOrCreateInventoryItemAsync(
        int productId,
        int minimumStock,
        CancellationToken cancellationToken)
    {
        var item = await _context.InventoryItems.FirstOrDefaultAsync(
            i => i.ProductId == productId, cancellationToken);
        if (item is not null)
            return item;

        item = new InventoryItem
        {
            ProductId = productId,
            MinStockLevel = Math.Max(0, minimumStock),
            UpdatedAt = DateTime.UtcNow
        };
        _context.InventoryItems.Add(item);
        return item;
    }

    private async Task RefreshAvailableQuantityAsync(
        InventoryItem item,
        CancellationToken cancellationToken)
    {
        var batches = await _context.StockBatches
            .Where(b => b.ProductId == item.ProductId && b.RemainingQuantity > 0)
            .ToListAsync(cancellationToken);
        foreach (var batch in batches)
            UpdateBatchExpiryStatus(batch);
        item.TotalQuantity = batches.Where(IsAvailable).Sum(b => b.RemainingQuantity);
    }

    private async Task SyncLegacyStockAsync(InventoryItem item, CancellationToken cancellationToken)
    {
        var stock = await _context.Stocks.FirstOrDefaultAsync(
            s => s.ProductId == item.ProductId, cancellationToken);
        if (stock is null)
        {
            stock = new Stock
            {
                ProductId = item.ProductId,
                ProductName = string.Empty,
                Barcode = string.Empty,
                Quantity = item.TotalQuantity,
                MinStockLevel = item.MinStockLevel,
                LastUpdated = DateTime.UtcNow
            };
            _context.Stocks.Add(stock);
        }
        else
        {
            stock.Quantity = item.TotalQuantity;
            stock.MinStockLevel = item.MinStockLevel;
            stock.LastUpdated = DateTime.UtcNow;
        }
    }

    private void AddTransaction(
        int productId,
        int? batchId,
        StockTransactionType type,
        int quantityChange,
        string? referenceCode,
        string? note,
        string legacyType,
        int quantityBefore = 0,
        int quantityAfter = 0,
        string createdBy = "System",
        decimal unitCost = 0,
        int appliedDiscountPercent = 0)
    {
        _context.StockTransactions.Add(new StockTransaction
        {
            ProductId = productId,
            BatchId = batchId,
            Type = type,
            TransactionType = legacyType,
            UnitCost = unitCost,
            AppliedDiscountPercent = appliedDiscountPercent,
            QuantityChange = quantityChange,
            QuantityBefore = quantityBefore,
            QuantityAfter = quantityAfter,
            ReferenceCode = referenceCode?.Trim() ?? string.Empty,
            ReferenceId = referenceCode?.Trim() ?? string.Empty,
            Note = note?.Trim() ?? string.Empty,
            ProductName = string.Empty,
            CreatedBy = createdBy,
            CreatedAt = DateTimeOffset.UtcNow,
            CreatedDate = DateTime.UtcNow
        });
    }

    private async Task<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction?> BeginTransactionAsync(
        CancellationToken cancellationToken)
    {
        return _context.Database.IsRelational()
            ? await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken)
            : null;
    }

    private static Task CommitTransactionAsync(
        Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction? transaction,
        CancellationToken cancellationToken) =>
        transaction is null ? Task.CompletedTask : transaction.CommitAsync(cancellationToken);

    private static void ValidateBatchRequest(ReceiveStockBatchRequest request)
    {
        if (request.ProductId <= 0 || request.Quantity <= 0 || request.CostPrice < 0 ||
            !request.ExpiryDate.HasValue)
            throw new ArgumentException("ProductId, hạn sử dụng, số lượng dương và giá vốn không âm là bắt buộc.");
        if (request.ManufactureDate.HasValue &&
            request.ManufactureDate.Value.Date > BusinessToday())
            throw new ArgumentException("Ngày sản xuất không được lớn hơn ngày hiện tại.");
        if (request.ManufactureDate.HasValue &&
            request.ExpiryDate.Value.Date <= request.ManufactureDate.Value.Date)
            throw new ArgumentException("Hạn sử dụng phải sau ngày sản xuất.");
    }

    private async Task<string> GenerateBatchCodeAsync(
        IReadOnlySet<string> reservedCodes,
        CancellationToken cancellationToken)
    {
        var prefix = $"LO-{BusinessToday():yyyyMMdd}-";
        var existing = await _context.StockBatches
            .Where(batch => batch.BatchCode.StartsWith(prefix))
            .Select(batch => batch.BatchCode)
            .ToListAsync(cancellationToken);
        var usedCodes = new HashSet<string>(existing, StringComparer.OrdinalIgnoreCase);
        usedCodes.UnionWith(reservedCodes);
        for (var sequence = 1; sequence <= 999; sequence++)
        {
            var candidate = $"{prefix}{sequence:000}";
            if (!usedCodes.Contains(candidate))
                return candidate;
        }

        throw new InvalidOperationException("Đã hết mã lô tự sinh trong ngày. Vui lòng nhập số lô thủ công.");
    }

    private static DateTime BusinessToday() =>
        DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).Date;

    private static bool UpdateBatchExpiryStatus(StockBatch batch)
    {
        if (batch.Status is StockBatchStatus.DISPOSED or StockBatchStatus.RETURNED_TO_SUPPLIER)
        {
            var terminalDiscountChanged = batch.DiscountPercent != 0;
            batch.DiscountPercent = 0;
            return terminalDiscountChanged;
        }

        var status = batch.ExpiryDate.HasValue
            ? (batch.ExpiryDate.Value.Date - BusinessToday()).Days switch
            {
                <= 0 => StockBatchStatus.EXPIRED,
                <= 7 => StockBatchStatus.NEAR_EXPIRY_50,
                <= 30 => StockBatchStatus.NEAR_EXPIRY_20,
                _ => StockBatchStatus.NORMAL
            }
            : StockBatchStatus.NORMAL;
        var discount = status switch
        {
            StockBatchStatus.NEAR_EXPIRY_20 => 20,
            StockBatchStatus.NEAR_EXPIRY_50 => 50,
            _ => 0
        };
        var changed = batch.Status != status || batch.DiscountPercent != discount;
        batch.Status = status;
        batch.DiscountPercent = discount;
        return changed;
    }

    private static bool IsAvailable(StockBatch batch) =>
        batch.RemainingQuantity > 0 &&
        batch.Status is not (StockBatchStatus.EXPIRED or StockBatchStatus.DISPOSED or StockBatchStatus.RETURNED_TO_SUPPLIER);

    private static void ValidateItems(IReadOnlyCollection<DeductStockItemDto>? items, bool requireUniqueProducts)
    {
        if (items is null || items.Count == 0 || items.Any(i => i.ProductId <= 0 || i.Quantity <= 0))
            throw new ArgumentException("Danh sách sản phẩm phải có ProductId và số lượng dương.");
        if (requireUniqueProducts && items.Select(i => i.ProductId).Distinct().Count() != items.Count)
            throw new ArgumentException("Không được có ProductId trùng lặp trong một yêu cầu.");
    }

    private static InventoryItemResponse ToResponse(InventoryItem item) =>
        new(item.ProductId, item.TotalQuantity, item.MinStockLevel,
            item.TotalQuantity <= item.MinStockLevel, item.UpdatedAt);

    private static StockBatchResponse ToResponse(StockBatch batch) =>
        new(batch.Id, batch.BatchCode, batch.ProductId, batch.ManufactureDate,
            batch.ExpiryDate, batch.InitialQuantity, batch.RemainingQuantity,
            batch.CostPrice, batch.DiscountPercent, batch.Status, batch.Supplier, batch.ReceivedAt);

    public async Task<IReadOnlyList<PublicProductAvailabilityResponse>> GetPublicAvailabilityAsync(
    CancellationToken cancellationToken)
{
    var today = BusinessToday();
    var batches = await _context.StockBatches
        .AsNoTracking()
        .Where(b =>
            b.RemainingQuantity > 0 &&
            b.Status != StockBatchStatus.DISPOSED &&
            b.Status != StockBatchStatus.RETURNED_TO_SUPPLIER &&
            b.Status != StockBatchStatus.EXPIRED)
        .Select(b => new { b.ProductId, b.RemainingQuantity, b.ExpiryDate })
        .ToListAsync(cancellationToken);

    var result = new List<PublicProductAvailabilityResponse>();
    foreach (var group in batches.GroupBy(b => b.ProductId).OrderBy(g => g.Key))
    {
        var valid = group
            .Where(b => !b.ExpiryDate.HasValue || (b.ExpiryDate.Value.Date - today).Days > 0)
            .Select(b => new
            {
                b.RemainingQuantity,
                b.ExpiryDate,
                Discount = b.ExpiryDate.HasValue
                    ? (b.ExpiryDate.Value.Date - today).Days switch
                    {
                        <= 7 => 50,
                        <= 30 => 20,
                        _ => 0
                    }
                    : 0
            })
            .ToList();

        var totalQty = valid.Sum(x => x.RemainingQuantity);
        var maxDiscount = valid.Count > 0 ? valid.Max(x => x.Discount) : 0;
        var discounted = maxDiscount > 0
            ? valid.Where(x => x.Discount == maxDiscount).ToList()
            : [];

        result.Add(new PublicProductAvailabilityResponse(
            ProductId: group.Key,
            AvailableQuantity: totalQty,
            InStock: totalQty > 0,
            DiscountPercent: maxDiscount,
            DiscountQuantity: discounted.Sum(x => x.RemainingQuantity),
            EarliestExpiryDate: discounted
                .Where(x => x.ExpiryDate.HasValue)
                .OrderBy(x => x.ExpiryDate)
                .Select(x => x.ExpiryDate)
                .FirstOrDefault()));
    }

    return result;
}
}
