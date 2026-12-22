using InventoryService.Data;
using InventoryService.DTOs;
using InventoryService.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniMart.Shared.Constants;
using MiniMart.Shared.Extensions;
using MiniMart.Shared.Responses;
using MiniMart.Shared.Security;

namespace InventoryService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class InventoryController : ControllerBase
{
    private readonly InventoryDbContext _context;

    public InventoryController(InventoryDbContext context)
    {
        _context = context;
    }

    [HttpGet("stock")]
    public async Task<ActionResult<ApiResponse<List<StockDto>>>> GetStock(
        [FromQuery] bool? lowStockOnly,
        [FromQuery] string? search)
    {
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
    public async Task<ActionResult<ApiResponse<StockDto>>> GetStockByProductId(int productId)
    {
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
        await _context.SaveChangesAsync();
        return Ok(ApiResponse<StockDto>.Ok(ToStockDto(stock)));
    }

    [HttpPost("stock/{productId}/adjust")]
    public async Task<ActionResult<ApiResponse<StockDto>>> AdjustStock(int productId, [FromBody] AdjustStockRequestDto request)
    {
        var stock = await _context.Stocks.FirstOrDefaultAsync(s => s.ProductId == productId);
        if (stock == null) return NotFound(ApiResponse<StockDto>.Fail("Không tìm thấy sản phẩm trong kho."));
        if (string.IsNullOrWhiteSpace(request.Reason)) return BadRequest(ApiResponse<StockDto>.Fail("Cần nhập lý do điều chỉnh."));
        var before = stock.Quantity;
        stock.Quantity = request.Quantity;
        stock.LastUpdated = DateTime.UtcNow;
        _context.StockTransactions.Add(new StockTransaction { ProductId = productId, ProductName = stock.ProductName,
            TransactionType = "Adjust", QuantityChange = request.Quantity - before, QuantityBefore = before,
            QuantityAfter = request.Quantity, ReferenceId = $"ADJ-{Guid.NewGuid():N}"[..20], Note = request.Reason.Trim(),
            CreatedBy = request.PerformedBy, CreatedDate = DateTime.UtcNow });
        await _context.SaveChangesAsync();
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
    public async Task<ActionResult<ApiResponse<bool>>> DeductStock([FromBody] DeductStockRequestDto request)
    {
        if (request.Items == null || !request.Items.Any() || request.Items.Any(i => i.ProductId <= 0 || i.Quantity <= 0) || request.Items.Select(i => i.ProductId).Distinct().Count() != request.Items.Count)
        {
            return BadRequest(ApiResponse<bool>.Fail("Danh sách sản phẩm trừ kho rỗng."));
        }

        // 1. Verify all products have sufficient stock
        var productIds = request.Items.Select(i => i.ProductId).ToList();
        var stockRecords = await _context.Stocks
            .Where(s => productIds.Contains(s.ProductId))
            .ToDictionaryAsync(s => s.ProductId);

        foreach (var item in request.Items)
        {
            if (!stockRecords.TryGetValue(item.ProductId, out var stock))
            {
                return BadRequest(ApiResponse<bool>.Fail($"Sản phẩm mã #{item.ProductId} không có dữ liệu tồn kho."));
            }

            if (stock.Quantity < item.Quantity)
            {
                return BadRequest(ApiResponse<bool>.Fail($"Sản phẩm '{stock.ProductName}' chỉ còn {stock.Quantity} trong kho, không đủ số lượng yêu cầu ({item.Quantity})."));
            }
        }

        // 2. Perform stock reduction and record transactions
        foreach (var item in request.Items)
        {
            var stock = stockRecords[item.ProductId];
            var before = stock.Quantity;
            stock.Quantity -= item.Quantity;
            stock.LastUpdated = DateTime.UtcNow;

            _context.StockTransactions.Add(new StockTransaction
            {
                ProductId = item.ProductId,
                ProductName = stock.ProductName,
                TransactionType = "Sale",
                QuantityChange = -item.Quantity,
                QuantityBefore = before,
                QuantityAfter = stock.Quantity,
                ReferenceId = request.OrderId,
                Note = $"Trừ kho cho đơn hàng #{request.OrderId}",
                CreatedBy = request.PerformedBy,
                CreatedDate = DateTime.UtcNow
            });
        }

        await _context.SaveChangesAsync();
        return Ok(ApiResponse<bool>.Ok(true, "Trừ kho thành công."));
    }

    [HttpPost("rollback")]
    public async Task<ActionResult<ApiResponse<bool>>> RollbackStock([FromBody] RollbackStockRequestDto request)
    {
        if (request.Items == null || !request.Items.Any())
        {
            return BadRequest(ApiResponse<bool>.Fail("Danh sách sản phẩm hoàn kho rỗng."));
        }

        var productIds = request.Items.Select(i => i.ProductId).ToList();
        var stockRecords = await _context.Stocks
            .Where(s => productIds.Contains(s.ProductId))
            .ToDictionaryAsync(s => s.ProductId);

        foreach (var item in request.Items)
        {
            if (stockRecords.TryGetValue(item.ProductId, out var stock))
            {
                var before = stock.Quantity;
                stock.Quantity += item.Quantity;
                stock.LastUpdated = DateTime.UtcNow;

                _context.StockTransactions.Add(new StockTransaction
                {
                    ProductId = item.ProductId,
                    ProductName = stock.ProductName,
                    TransactionType = "Rollback",
                    QuantityChange = item.Quantity,
                    QuantityBefore = before,
                    QuantityAfter = stock.Quantity,
                    ReferenceId = request.OrderId,
                    Note = $"Hoàn kho do hủy/lỗi đơn hàng #{request.OrderId}. Lý do: {request.Reason}",
                    CreatedBy = "System",
                    CreatedDate = DateTime.UtcNow
                });
            }
        }

        await _context.SaveChangesAsync();
        return Ok(ApiResponse<bool>.Ok(true, "Hoàn kho thành công."));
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

        foreach (var item in dto.Items)
        {
            receipt.Details.Add(new ImportReceiptDetail
            {
                ProductId = item.ProductId,
                ProductName = item.ProductName,
                Quantity = item.Quantity,
                ImportPrice = item.ImportPrice
            });

            // Update or create Stock
            var stock = await _context.Stocks.FirstOrDefaultAsync(s => s.ProductId == item.ProductId);
            var before = 0;
            if (stock == null)
            {
                stock = new Stock
                {
                    ProductId = item.ProductId,
                    ProductName = item.ProductName,
                    Barcode = item.Barcode,
                    Quantity = item.Quantity,
                    MinStockLevel = 10,
                    LastUpdated = DateTime.UtcNow
                };
                _context.Stocks.Add(stock);
            }
            else
            {
                before = stock.Quantity;
                stock.Quantity += item.Quantity;
                stock.LastUpdated = DateTime.UtcNow;
            }

            _context.StockTransactions.Add(new StockTransaction
            {
                ProductId = item.ProductId,
                ProductName = item.ProductName,
                TransactionType = "Import",
                QuantityChange = item.Quantity,
                QuantityBefore = before,
                QuantityAfter = before + item.Quantity,
                ReferenceId = receiptNumber,
                Note = $"Nhập hàng từ phiếu nhập #{receiptNumber}",
                CreatedBy = dto.CreatedBy,
                CreatedDate = DateTime.UtcNow
            });
        }

        _context.ImportReceipts.Add(receipt);
        await _context.SaveChangesAsync();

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
        [FromQuery] int pageSize = 20)
    {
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
}
