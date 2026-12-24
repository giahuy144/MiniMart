using Microsoft.EntityFrameworkCore;
using MiniMart.Shared.Responses;
using ProductService.Data;
using ProductService.DTOs;
using ProductService.Models;

namespace ProductService.Services;

public class ProductBusinessService : IProductService
{
    private readonly ProductDbContext _context;

    public ProductBusinessService(ProductDbContext context)
    {
        _context = context;
    }

    public async Task<PagedResponse<ProductDto>> GetProductsAsync(
        string? search, int? categoryId, string? status, int page, int pageSize)
    {
        page = page < 1 ? 1 : page;
        pageSize = pageSize < 1 ? 20 : Math.Min(pageSize, 100);

        var query = _context.Products.AsNoTracking().Include(p => p.Category).AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            query = query.Where(p =>
                p.Name.ToLower().Contains(s) ||
                p.Barcode.Contains(s) ||
                p.Sku.ToLower().Contains(s));
        }

        if (categoryId.HasValue && categoryId.Value > 0)
            query = query.Where(p => p.CategoryId == categoryId.Value);

        if (!string.IsNullOrWhiteSpace(status))
        {
            var currentStatus = status.Trim().ToLower();
            query = query.Where(p => p.Status.ToLower() == currentStatus);
        }

        var total = await query.CountAsync();

        var items = await query
            .OrderBy(p => p.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(p => MapToProductDto(p))
            .ToListAsync();

        return PagedResponse<ProductDto>.Create(items, total, page, pageSize);
        }

    public async Task<List<CategoryDto>> GetCategoriesAsync()
    {
        return await _context.Categories
            .OrderBy(c => c.Id)
            .Select(c => new CategoryDto
            {
                Id = c.Id,
                Name = c.Name,
                Description = c.Description
        })
            .ToListAsync();
        }

    public async Task<ApiResponse<ProductDto>> GetProductByIdAsync(int id)
    {
        var product = await _context.Products
            .Include(p => p.Category)
            .Include(p => p.Supplier)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (product == null)
            return ApiResponse<ProductDto>.Fail("KhÃ´ng tÃ¬m tháº¥y sáº£n pháº©m.");

        return ApiResponse<ProductDto>.Ok(MapToProductDto(product));
        }

    public async Task<ApiResponse<ProductDto>> GetProductByBarcodeAsync(string barcode)
    {
        var product = await _context.Products
            .Include(p => p.Category)
            .Include(p => p.Supplier)
            .FirstOrDefaultAsync(p => p.Barcode == barcode.Trim());

        if (product == null)
            return ApiResponse<ProductDto>.Fail($"KhÃ´ng tÃ¬m tháº¥y sáº£n pháº©m vá»›i mÃ£ barcode: {barcode
        }");

        return ApiResponse<ProductDto>.Ok(MapToProductDto(product));
        }

    public async Task<ApiResponse<ProductDto>> CreateProductAsync(CreateProductDto dto)
    {
        // Tá»± Ä‘á»™ng sinh mÃ£ váº¡ch 13 sá»‘ náº¿u ngÆ°á»i dÃ¹ng Ä‘á»ƒ trá»‘ng khi táº¡o sáº£n pháº©m má»›i.
        var barcode = string.IsNullOrWhiteSpace(dto.Barcode)
            ? await GenerateUniqueBarcodeAsync()
            : dto.Barcode.Trim();

        if (await _context.Products.AnyAsync(p => p.Barcode == barcode))
            return ApiResponse<ProductDto>.Fail("MÃ£ Barcode Ä‘Ã£ tá»“n táº¡i trong há»‡ thá»‘ng.");

        if (!await _context.Categories.AnyAsync(c => c.Id == dto.CategoryId))
            return ApiResponse<ProductDto>.Fail("Danh má»¥c sáº£n pháº©m khÃ´ng tá»“n táº¡i.");

        if (dto.SupplierId.HasValue && !await _context.Suppliers.AnyAsync(s => s.Id == dto.SupplierId.Value))
            return ApiResponse<ProductDto>.Fail("NhÃ  cung cáº¥p khÃ´ng tá»“n táº¡i.");

        var product = new Product
        {
            Barcode = barcode,
            Sku = string.IsNullOrWhiteSpace(dto.Sku) ? $"SKU-{DateTime.UtcNow.Ticks % 1000000
        }" : dto.Sku.Trim(),
            Name = dto.Name.Trim(),
            Description = dto.Description,
            Unit = dto.Unit,
            CostPrice = dto.CostPrice,
            SellingPrice = dto.SellingPrice,
            ImageUrl = dto.ImageUrl,
            CategoryId = dto.CategoryId,
            SupplierId = dto.SupplierId,
            Status = "Active",
            ExpiryDate = dto.ExpiryDate,
            CreatedAt = DateTime.UtcNow
        };

        _context.Products.Add(product);
        await _context.SaveChangesAsync();

        await _context.Entry(product).Reference(p => p.Category).LoadAsync();
        await _context.Entry(product).Reference(p => p.Supplier).LoadAsync();

        return ApiResponse<ProductDto>.Ok(MapToProductDto(product), "Táº¡o má»›i sáº£n pháº©m thÃ nh cÃ´ng.");
        }

    public async Task<ApiResponse<ProductDto>> UpdateProductAsync(int id, UpdateProductDto dto)
    {
        var product = await _context.Products.FindAsync(id);
        if (product == null)
            return ApiResponse<ProductDto>.Fail("KhÃ´ng tÃ¬m tháº¥y sáº£n pháº©m cáº§n cáº­p nháº­t.");

        var barcode = dto.Barcode?.Trim();
        if (!string.IsNullOrWhiteSpace(barcode) && barcode != product.Barcode)
        {
            if (await _context.Products.AnyAsync(p => p.Barcode == barcode && p.Id != id))
                return ApiResponse<ProductDto>.Fail("MÃ£ Barcode má»›i Ä‘Ã£ bá»‹ trÃ¹ng vá»›i sáº£n pháº©m khÃ¡c.");
            product.Barcode = barcode;
        }

        if (!await _context.Categories.AnyAsync(c => c.Id == dto.CategoryId))
            return ApiResponse<ProductDto>.Fail("Danh má»¥c sáº£n pháº©m khÃ´ng tá»“n táº¡i.");

        if (dto.SupplierId.HasValue && !await _context.Suppliers.AnyAsync(s => s.Id == dto.SupplierId.Value))
            return ApiResponse<ProductDto>.Fail("NhÃ  cung cáº¥p khÃ´ng tá»“n táº¡i.");

        product.Sku = dto.Sku?.Trim() ?? product.Sku;
        product.Name = dto.Name.Trim();
        product.Description = dto.Description;
        product.Unit = dto.Unit;
        product.CostPrice = dto.CostPrice;
        product.SellingPrice = dto.SellingPrice;
        product.ImageUrl = dto.ImageUrl;
        product.CategoryId = dto.CategoryId;
        product.SupplierId = dto.SupplierId;
        product.Status = dto.Status;
        product.ExpiryDate = dto.ExpiryDate ?? product.ExpiryDate;
        product.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        await _context.Entry(product).Reference(p => p.Category).LoadAsync();
        await _context.Entry(product).Reference(p => p.Supplier).LoadAsync();

        return ApiResponse<ProductDto>.Ok(MapToProductDto(product), "Cáº­p nháº­t sáº£n pháº©m thÃ nh cÃ´ng.");
        }

    public async Task<ApiResponse<bool>> ChangeStatusAsync(int id, string status)
    {
        var product = await _context.Products.FindAsync(id);
        if (product == null)
            return ApiResponse<bool>.Fail("KhÃ´ng tÃ¬m tháº¥y sáº£n pháº©m.");

        if (status != "Active" && status != "Inactive")
            return ApiResponse<bool>.Fail("Tráº¡ng thÃ¡i chá»‰ Ä‘Æ°á»£c phÃ©p lÃ  Active hoáº·c Inactive.");

        product.Status = status;
        product.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        return ApiResponse<bool>.Ok(true, $"ÄÃ£ cáº­p nháº­t tráº¡ng thÃ¡i sáº£n pháº©m thÃ nh: {status
        }");
        }

    public async Task<ApiResponse<bool>> DeleteProductAsync(int id)
    {
        var product = await _context.Products.FindAsync(id);
        if (product == null)
            return ApiResponse<bool>.Fail("KhÃ´ng tÃ¬m tháº¥y sáº£n pháº©m cáº§n xÃ³a.");

        _context.Products.Remove(product);
        await _context.SaveChangesAsync();

        return ApiResponse<bool>.Ok(true, "XÃ³a sáº£n pháº©m thÃ nh cÃ´ng.");
        }

    private static ProductDto MapToProductDto(Product product) => new()
    {
        Id = product.Id,
        Barcode = product.Barcode,
        Sku = product.Sku,
        Name = product.Name,
        Description = product.Description,
        Unit = product.Unit,
        CostPrice = product.CostPrice,
        SellingPrice = product.SellingPrice,
        ImageUrl = product.ImageUrl,
        CategoryId = product.CategoryId,
        CategoryName = product.Category?.Name ?? string.Empty,
        SupplierId = product.SupplierId,
        SupplierName = product.Supplier?.Name,
        Status = product.Status,
        ExpiryDate = product.ExpiryDate,
        CreatedAt = product.CreatedAt,
        UpdatedAt = product.UpdatedAt
    };

    private async Task<string> GenerateUniqueBarcodeAsync()
    {
        for (var i = 0; i < 10; i++)
        {
            var candidate = $"893{Random.Shared.NextInt64(1000000000, 9999999999)}";
            if (!await _context.Products.AnyAsync(p => p.Barcode == candidate))
            {
                return candidate;
            }
        }

        return $"893{DateTime.UtcNow.Ticks % 10000000000:D10}";
    }
}
