using InventoryService.Data;
using InventoryService.DTOs;
using InventoryService.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MiniMart.Shared.Constants;
using MiniMart.Shared.Extensions;
using MiniMart.Shared.Responses;
using MiniMart.Shared.Security;
using InventoryService.Services;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;

namespace InventoryService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class InventoryController : ControllerBase
{
    private readonly InventoryDbContext _context;
    private readonly IInventoryService _inventoryService;

    [ActivatorUtilitiesConstructor]
    public InventoryController(InventoryDbContext context, IInventoryService inventoryService)
    {
        _context = context;
        _inventoryService = inventoryService;
    }

    public InventoryController(InventoryDbContext context)
        : this(context, new InventoryService.Services.InventoryService(context))
    {
    }

    [HttpGet("public/availability")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<PublicProductAvailabilityResponse>>>> GetPublicAvailability(
    CancellationToken cancellationToken)
    {
    var data = await _inventoryService.GetPublicAvailabilityAsync(cancellationToken);
    return Ok(ApiResponse<IReadOnlyList<PublicProductAvailabilityResponse>>.Ok(data));
    }

    [HttpGet("items")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<InventoryItemResponse>>>> GetInventoryItems(
        CancellationToken cancellationToken)
    {
        var items = await _inventoryService.GetItemsAsync(cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<InventoryItemResponse>>.Ok(items));
    }

    [HttpGet("items/{productId:int}")]
    public async Task<ActionResult<ApiResponse<InventoryItemResponse>>> GetInventoryItem(
        int productId,
        CancellationToken cancellationToken)
    {
        var item = await _inventoryService.GetItemAsync(productId, cancellationToken);
        return item is null
            ? NotFound(ApiResponse<InventoryItemResponse>.Fail("Không tìm thấy tồn kho cho sản phẩm này."))
            : Ok(ApiResponse<InventoryItemResponse>.Ok(item));
    }

    [HttpGet("low-stock")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<InventoryItemResponse>>>> GetLowStock(
        CancellationToken cancellationToken)
    {
        var items = await _inventoryService.GetLowStockAsync(cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<InventoryItemResponse>>.Ok(items));
    }

    [HttpGet("batches")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<StockBatchResponse>>>> GetBatches(
        [FromQuery] int? productId,
        CancellationToken cancellationToken)
    {
        var batches = await _inventoryService.GetBatchesAsync(productId, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<StockBatchResponse>>.Ok(batches));
    }

    [HttpGet("batches/expiring")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<StockBatchResponse>>>> GetExpiringBatches(
        [FromQuery] int days = 30,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var batches = await _inventoryService.GetExpiringBatchesAsync(days, cancellationToken);
            return Ok(ApiResponse<IReadOnlyList<StockBatchResponse>>.Ok(batches));
        }
        catch (ArgumentOutOfRangeException ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpPost("import")]
    public async Task<ActionResult<ApiResponse<StockBatchResponse>>> ImportBatch(
        [FromBody] ReceiveStockBatchRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var batch = await _inventoryService.ReceiveBatchAsync(request, cancellationToken);
            return Created(
                $"/api/inventory/batches?productId={batch.ProductId}",
                ApiResponse<StockBatchResponse>.Ok(batch, "Nhập lô hàng thành công."));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<StockBatchResponse>.Fail(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(ApiResponse<StockBatchResponse>.Fail(ex.Message));
        }
    }

    [HttpPost("batches")]
    public async Task<ActionResult<ApiResponse<StockBatchResponse>>> ReceiveBatch(
        [FromBody] ReceiveStockBatchRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var batch = await _inventoryService.ReceiveBatchAsync(request, cancellationToken);
            return Ok(ApiResponse<StockBatchResponse>.Ok(batch, "Nhập lô hàng thành công."));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<StockBatchResponse>.Fail(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(ApiResponse<StockBatchResponse>.Fail(ex.Message));
        }
    }

    [HttpPost("disposals")]
    public async Task<ActionResult<ApiResponse<DisposalRecordResponse>>> DisposeStock(
        [FromBody] DisposeStockRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var record = await _inventoryService.CreateDisposalRecordAsync(
                request.BatchId,
                request.Quantity,
                DisposalRecordType.DISPOSAL,
                request.Reason,
                CurrentUserName(),
                request.ReferenceCode,
                cancellationToken);
            return Ok(ApiResponse<DisposalRecordResponse>.Ok(
                record, "Đã lập biên bản tiêu hủy, đang chờ Admin duyệt."));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<DisposalRecordResponse>.Fail(ex.Message));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<DisposalRecordResponse>.Fail(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(ApiResponse<DisposalRecordResponse>.Fail(ex.Message));
        }
    }

    [HttpGet("disposals")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<DisposalRecordResponse>>>> GetDisposalRecords(
        [FromQuery] string? status,
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to,
        CancellationToken cancellationToken)
    {
        try
        {
            var records = await _inventoryService.GetDisposalRecordsAsync(
                status, from, to, cancellationToken);
            return Ok(ApiResponse<IReadOnlyList<DisposalRecordResponse>>.Ok(records));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<IReadOnlyList<DisposalRecordResponse>>.Fail(ex.Message));
        }
    }

    [InternalOrRoles(RoleConstants.Admin)]
    [HttpPost("disposals/{id:int}/approve")]
    public async Task<ActionResult<ApiResponse<DisposalRecordResponse>>> ApproveDisposalRecord(
        int id,
        CancellationToken cancellationToken)
    {
        try
        {
            var record = await _inventoryService.ApproveDisposalRecordAsync(
                id, CurrentUserName(), cancellationToken);
            return Ok(ApiResponse<DisposalRecordResponse>.Ok(record, "Đã duyệt biên bản."));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<DisposalRecordResponse>.Fail(ex.Message));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<DisposalRecordResponse>.Fail(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(ApiResponse<DisposalRecordResponse>.Fail(ex.Message));
        }
    }

    [HttpPost("batches/{batchId:int}/dispose")]
    public async Task<ActionResult<ApiResponse<DisposalRecordResponse>>> DisposeBatch(
        int batchId,
        [FromBody] DisposeBatchRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _inventoryService.DisposeBatchAsync(
                batchId, request.Reason, CurrentUserName(), request.ReferenceCode, cancellationToken);
            return Ok(ApiResponse<DisposalRecordResponse>.Ok(
                result, "Đã lập biên bản tiêu hủy, đang chờ Admin duyệt."));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<DisposalRecordResponse>.Fail(ex.Message));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<DisposalRecordResponse>.Fail(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(ApiResponse<DisposalRecordResponse>.Fail(ex.Message));
        }
    }

    [HttpPost("batches/{batchId:int}/return-supplier")]
    public async Task<ActionResult<ApiResponse<DisposalRecordResponse>>> ReturnBatchToSupplier(
        int batchId,
        [FromBody] ReturnSupplierRequest? request,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _inventoryService.ReturnToSupplierAsync(
                batchId,
                request?.Reason ?? "Trả nhà cung cấp",
                CurrentUserName(),
                request?.ReferenceCode,
                cancellationToken);
            return Ok(ApiResponse<DisposalRecordResponse>.Ok(
                result, "Đã lập biên bản trả nhà cung cấp, đang chờ Admin duyệt."));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<DisposalRecordResponse>.Fail(ex.Message));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<DisposalRecordResponse>.Fail(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(ApiResponse<DisposalRecordResponse>.Fail(ex.Message));
        }
    }

    [InternalOrRoles(RoleConstants.Admin)]
    [HttpGet("reports/disposal-loss")]
    public async Task<ActionResult<ApiResponse<DisposalLossReportResponse>>> GetDisposalLoss(
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to,
        CancellationToken cancellationToken)
    {
        try
        {
            var totalLoss = await _inventoryService.GetDisposalLossAsync(from, to, cancellationToken);
            return Ok(ApiResponse<DisposalLossReportResponse>.Ok(
                new DisposalLossReportResponse(from, to, totalLoss)));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<DisposalLossReportResponse>.Fail(ex.Message));
        }
    }

    [HttpPost("reconciliations")]
    public async Task<ActionResult<ApiResponse<InventoryItemResponse>>> ReconcileStock(
        [FromBody] ReconcileStockRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var item = await _inventoryService.ReconcileAsync(request, cancellationToken);
            return Ok(ApiResponse<InventoryItemResponse>.Ok(item, "Kiểm kê và cân bằng tồn kho thành công."));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<InventoryItemResponse>.Fail(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(ApiResponse<InventoryItemResponse>.Fail(ex.Message));
        }
    }

    [HttpGet("stock")]
    public async Task<ActionResult<ApiResponse<List<StockDto>>>> GetStock(
        [FromQuery] bool? lowStockOnly,
        [FromQuery] string? search,
        CancellationToken cancellationToken)
    {
        await _inventoryService.GetItemsAsync(cancellationToken);
        var query = _context.Stocks.AsQueryable();

        if (lowStockOnly == true)
        {
            query = query.Where(s => s.Quantity <= s.MinStockLevel);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            query = query.Where(x => x.ProductName.ToLower().Contains(s) || x.Barcode.Contains(s));
        }

        var list = await query
            .OrderBy(s => s.Quantity)
            .Select(s => new StockDto
            {
                Id = s.Id,
                ProductId = s.ProductId,
                ProductName = s.ProductName,
                Barcode = s.Barcode,
                Quantity = s.Quantity,
                MinStockLevel = s.MinStockLevel,
                IsLowStock = s.Quantity <= s.MinStockLevel,
                LastUpdated = s.LastUpdated
            })
            .ToListAsync();

        return Ok(ApiResponse<List<StockDto>>.Ok(list));
    }

    [HttpGet("stock/{productId}")]
    public async Task<ActionResult<ApiResponse<StockDto>>> GetStockByProductId(
        int productId,
        CancellationToken cancellationToken)
    {
        await _inventoryService.GetItemAsync(productId, cancellationToken);
        var stock = await _context.Stocks.FirstOrDefaultAsync(s => s.ProductId == productId);
        if (stock == null)
        {
            return NotFound(ApiResponse<StockDto>.Fail("Không tìm thấy thông tin tồn kho cho sản phẩm này."));
        }

        var dto = new StockDto
        {
            Id = stock.Id,
            ProductId = stock.ProductId,
            ProductName = stock.ProductName,
            Barcode = stock.Barcode,
            Quantity = stock.Quantity,
            MinStockLevel = stock.MinStockLevel,
            IsLowStock = stock.Quantity <= stock.MinStockLevel,
            LastUpdated = stock.LastUpdated
        };

        return Ok(ApiResponse<StockDto>.Ok(dto));
    }

    [HttpPut("stock/{productId}/threshold")]
    public async Task<ActionResult<ApiResponse<StockDto>>> UpdateMinimumStock(int productId, [FromBody] UpdateStockRequestDto request)
    {
        var stock = await _context.Stocks.FirstOrDefaultAsync(s => s.ProductId == productId);
        if (stock == null) return NotFound(ApiResponse<StockDto>.Fail("Không tìm thấy sản phẩm trong kho."));
        stock.MinStockLevel = request.MinStockLevel;
        stock.LastUpdated = DateTime.UtcNow;
        var item = await _context.InventoryItems.FirstOrDefaultAsync(i => i.ProductId == productId);
        if (item != null)
        {
            item.MinStockLevel = request.MinStockLevel;
            item.UpdatedAt = DateTime.UtcNow;
        }
        await _context.SaveChangesAsync();
        return Ok(ApiResponse<StockDto>.Ok(ToStockDto(stock)));
    }

    [HttpPost("stock/{productId}/adjust")]
    public async Task<ActionResult<ApiResponse<StockDto>>> AdjustStock(int productId, [FromBody] AdjustStockRequestDto request)
    {
        var stock = await _context.Stocks.FirstOrDefaultAsync(s => s.ProductId == productId);
        if (stock == null) return NotFound(ApiResponse<StockDto>.Fail("Không tìm thấy sản phẩm trong kho."));
        if (string.IsNullOrWhiteSpace(request.Reason)) return BadRequest(ApiResponse<StockDto>.Fail("Cần nhập lý do điều chỉnh."));
        try
        {
            await _inventoryService.ReconcileAsync(new ReconcileStockRequest
            {
                ProductId = productId,
                ActualQuantity = request.Quantity,
                Reason = request.Reason,
                PerformedBy = request.PerformedBy
            }, HttpContext.RequestAborted);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<StockDto>.Fail(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(ApiResponse<StockDto>.Fail(ex.Message));
        }
        stock = await _context.Stocks.FirstAsync(s => s.ProductId == productId);
        return Ok(ApiResponse<StockDto>.Ok(ToStockDto(stock)));
    }

    [HttpGet("import-receipts")]
    public async Task<ActionResult<ApiResponse<PagedResponse<ImportReceiptDto>>>> GetImportReceipts([FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var query = _context.ImportReceipts.AsNoTracking().OrderByDescending(r => r.CreatedDate);
        var total = await query.CountAsync();
        var receipts = await query.Skip((page - 1) * pageSize).Take(pageSize).Include(r => r.Details).ToListAsync();
        var items = receipts.Select(ToReceiptDto).ToList();
        return Ok(ApiResponse<PagedResponse<ImportReceiptDto>>.Ok(PagedResponse<ImportReceiptDto>.Create(items, total, page, pageSize)));
    }

    [HttpGet("import-receipts/{id:int}")]
    public async Task<ActionResult<ApiResponse<ImportReceiptDto>>> GetImportReceipt(int id)
    {
        var receipt = await _context.ImportReceipts.AsNoTracking().Include(r => r.Details).FirstOrDefaultAsync(r => r.Id == id);
        return receipt == null ? NotFound(ApiResponse<ImportReceiptDto>.Fail("Không tìm thấy phiếu nhập.")) : Ok(ApiResponse<ImportReceiptDto>.Ok(ToReceiptDto(receipt)));
    }

    [HttpPost("deduct")]
    public async Task<ActionResult<ApiResponse<DeductStockResponse>>> DeductStock(
        [FromBody] DeductStockRequestDto request,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _inventoryService.DeductAsync(request, cancellationToken);
            return Ok(ApiResponse<DeductStockResponse>.Ok(result, "Trừ kho thành công theo FEFO."));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<DeductStockResponse>.Fail(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(ApiResponse<DeductStockResponse>.Fail(ex.Message));
        }
    }

    [HttpPost("rollback")]
    public async Task<ActionResult<ApiResponse<bool>>> RollbackStock(
        [FromBody] RollbackStockRequestDto request,
        CancellationToken cancellationToken)
    {
        try
        {
            await _inventoryService.RollbackAsync(request, cancellationToken);
            return Ok(ApiResponse<bool>.Ok(true, "Hoàn kho thành công."));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<bool>.Fail(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(ApiResponse<bool>.Fail(ex.Message));
        }
    }

    [HttpPost("import-receipts")]
    public async Task<ActionResult<ApiResponse<ImportReceiptDto>>> CreateImportReceipt([FromBody] CreateImportReceiptDto dto)
    {
        if (dto.Items == null || !dto.Items.Any() || dto.Items.Any(i => i.ProductId <= 0 || i.Quantity <= 0 || i.ImportPrice < 0) || dto.Items.Select(i => i.ProductId).Distinct().Count() != dto.Items.Count)
        {
            return BadRequest(ApiResponse<ImportReceiptDto>.Fail("Phiếu nhập phải có ít nhất 1 sản phẩm."));
        }

        var receiptNumber = $"PN-{DateTime.UtcNow:yyyyMMddHHmmssfff}-{Guid.NewGuid():N}"[..36];
        var receipt = new ImportReceipt
        {
            ReceiptNumber = receiptNumber,
            SupplierId = dto.SupplierId,
            SupplierName = dto.SupplierName,
            CreatedBy = dto.CreatedBy,
            CreatedDate = DateTime.UtcNow,
            TotalAmount = dto.Items.Sum(i => i.Quantity * i.ImportPrice),
            Status = "Confirmed",
            Note = dto.Note
        };

        var batches = new List<ReceiveStockBatchRequest>();
        foreach (var item in dto.Items)
        {
            receipt.Details.Add(new ImportReceiptDetail
            {
                ProductId = item.ProductId,
                ProductName = item.ProductName,
                Quantity = item.Quantity,
                ImportPrice = item.ImportPrice
            });

            batches.Add(new ReceiveStockBatchRequest
            {
                ProductId = item.ProductId,
                BatchCode = item.BatchCode,
                Quantity = item.Quantity,
                CostPrice = item.ImportPrice,
                ManufactureDate = item.ManufactureDate,
                ExpiryDate = item.ExpiryDate,
                Supplier = dto.SupplierName,
                ReferenceCode = receiptNumber,
                Note = $"Nhập hàng từ phiếu nhập #{receiptNumber}"
            });
        }

        _context.ImportReceipts.Add(receipt);
        try
        {
            await _inventoryService.ReceiveBatchesAsync(batches, HttpContext.RequestAborted);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<ImportReceiptDto>.Fail(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(ApiResponse<ImportReceiptDto>.Fail(ex.Message));
        }

        var resultDto = ToReceiptDto(receipt);

        return Ok(ApiResponse<ImportReceiptDto>.Ok(resultDto, "Tạo phiếu nhập và cập nhật tồn kho thành công."));
    }

    [HttpGet("transactions")]
    public async Task<ActionResult<ApiResponse<List<StockTransaction>>>> GetTransactions([FromQuery] int? productId)
    {
        var query = _context.StockTransactions.AsQueryable();
        if (productId.HasValue && productId.Value > 0)
        {
            query = query.Where(t => t.ProductId == productId.Value);
        }

        var list = await query.OrderByDescending(t => t.CreatedDate).Take(100).ToListAsync();
        return Ok(ApiResponse<List<StockTransaction>>.Ok(list));
    }

    // Route mới phân trang cho ReportService (giữ nguyên endpoint transactions cũ)
    [InternalOrRoles(RoleConstants.Admin)]
    [HttpGet("reports/transactions")]
    public async Task<ActionResult<PagedResponse<StockTransaction>>> GetTransactionsReport(
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null,
        [FromQuery] string? transactionType = null,
        [FromQuery] int? productId = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        if (!DateRangeHelper.TryNormalizeUtcRange(fromDate, toDate, out var fromUtc, out var toExclusiveUtc, out var dateError))
        {
            return BadRequest(ApiResponse<object>.Fail(dateError!));
        }

        var normalizedPage = Math.Max(1, page);
        var normalizedPageSize = Math.Clamp(pageSize, 1, 100);

        var query = _context.StockTransactions.AsNoTracking().AsQueryable();

        if (fromUtc.HasValue)
        {
            query = query.Where(t => t.CreatedDate >= fromUtc.Value);
        }

        if (toExclusiveUtc.HasValue)
        {
            query = query.Where(t => t.CreatedDate < toExclusiveUtc.Value);
        }

        if (!string.IsNullOrWhiteSpace(transactionType))
        {
            var type = transactionType.Trim().ToLower();
            query = query.Where(t => t.TransactionType.ToLower() == type);
        }

        if (productId.HasValue && productId.Value > 0)
        {
            query = query.Where(t => t.ProductId == productId.Value);
        }

        var total = await query.CountAsync();
        var items = await query
            .OrderByDescending(t => t.CreatedDate)
            .ThenByDescending(t => t.Id)
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .ToListAsync();

        return Ok(PagedResponse<StockTransaction>.Create(items, total, normalizedPage, normalizedPageSize));
    }

    // Route mới phân trang cho ReportService (giữ nguyên endpoint stock cũ)
    [InternalOrRoles(RoleConstants.Admin)]
    [HttpGet("reports/stock")]
    public async Task<ActionResult<PagedResponse<StockDto>>> GetStockReport(
        [FromQuery] bool? lowStockOnly = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        await _inventoryService.GetItemsAsync(cancellationToken);
        var normalizedPage = Math.Max(1, page);
        var normalizedPageSize = Math.Clamp(pageSize, 1, 100);

        var query = _context.Stocks.AsNoTracking().AsQueryable();

        if (lowStockOnly == true)
        {
            query = query.Where(s => s.Quantity <= s.MinStockLevel);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            query = query.Where(x => x.ProductName.ToLower().Contains(s) || x.Barcode.Contains(s));
        }

        var total = await query.CountAsync();
        var items = await query
            .OrderBy(s => s.Quantity)
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .Select(s => new StockDto
            {
                Id = s.Id,
                ProductId = s.ProductId,
                ProductName = s.ProductName,
                Barcode = s.Barcode,
                Quantity = s.Quantity,
                MinStockLevel = s.MinStockLevel,
                IsLowStock = s.Quantity <= s.MinStockLevel,
                LastUpdated = s.LastUpdated
            })
            .ToListAsync();

        return Ok(PagedResponse<StockDto>.Create(items, total, normalizedPage, normalizedPageSize));
    }
    private static StockDto ToStockDto(Stock s) => new() { Id=s.Id, ProductId=s.ProductId, ProductName=s.ProductName, Barcode=s.Barcode, Quantity=s.Quantity, MinStockLevel=s.MinStockLevel, IsLowStock=s.IsLowStock, LastUpdated=s.LastUpdated };
    private static ImportReceiptDto ToReceiptDto(ImportReceipt r) => new() { Id=r.Id, ReceiptNumber=r.ReceiptNumber, SupplierId=r.SupplierId, SupplierName=r.SupplierName, CreatedBy=r.CreatedBy, CreatedDate=r.CreatedDate, TotalAmount=r.TotalAmount, Status=r.Status, Note=r.Note, Details=r.Details.Select(d => new ImportReceiptDetailDto { ProductId=d.ProductId, ProductName=d.ProductName, Quantity=d.Quantity, ImportPrice=d.ImportPrice }).ToList() };

    private string CurrentUserName() =>
        User.FindFirst(ClaimTypes.Name)?.Value ??
        User.FindFirst("name")?.Value ??
        User.Identity?.Name ??
        "Thủ kho";
}


