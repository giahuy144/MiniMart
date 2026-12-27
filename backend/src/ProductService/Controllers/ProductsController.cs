
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniMart.Shared.Constants;
using MiniMart.Shared.Responses;
using MiniMart.Shared.Security;
using ProductService.Data;
using ProductService.DTOs;
using ProductService.Models;

namespace ProductService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ProductsController : ControllerBase
{
    private readonly ProductDbContext _context;

    public ProductsController(ProductDbContext context)
    {
        _context = context;
    }

    // ==========================================
    // 1. LẤY DANH SÁCH SẢN PHẨM
    // GET: api/Products
    // GET: api/Products?search=Sua
    // GET: api/Products?categoryId=1
    // GET: api/Products?status=Active
    // GET: api/Products?page=1&pageSize=20
    // ==========================================
    private bool CanViewInternalFields()
    {
        return User.Identity?.IsAuthenticated == true &&
               (User.IsInRole("Admin") ||
                User.IsInRole("Cashier") ||
                User.IsInRole("Stockkeeper"));
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<PagedResponse<ProductDto>>> GetProducts(
        [FromQuery] string? search,
        [FromQuery] int? categoryId,
        [FromQuery] string? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        page = page < 1 ? 1 : page;
        pageSize = pageSize < 1 ? 20 : Math.Min(pageSize, 100);

        var query = _context.Products
            .Include(p => p.Category)
            .Include(p => p.Supplier)
            .AsQueryable();

        // Tìm kiếm theo tên, barcode hoặc SKU
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();

            query = query.Where(p =>
                p.Name.ToLower().Contains(s) ||
                p.Barcode.Contains(s) ||
                p.Sku.ToLower().Contains(s));
        }

        // Lọc theo danh mục
        if (categoryId.HasValue && categoryId.Value > 0)
        {
            query = query.Where(p => p.CategoryId == categoryId.Value);
        }

        // Lọc theo trạng thái
                // Lọc theo trạng thái (khách hàng / guest mặc định chỉ xem sản phẩm Active)
        if (!string.IsNullOrWhiteSpace(status))
        {
            var currentStatus = status.Trim().ToLower();
            query = query.Where(p => p.Status.ToLower() == currentStatus);
        }
        else if (!CanViewInternalFields())
        {
            query = query.Where(p => p.Status.ToLower() == "active");
        }

        var total = await query.CountAsync();

        var canViewInternal = CanViewInternalFields();
        var items = await query
            .OrderBy(p => p.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(p => new ProductDto
            {
                Id = p.Id,
                Barcode = p.Barcode,
                Sku = p.Sku,
                Name = p.Name,
                Description = p.Description,
                Unit = p.Unit,
                CostPrice = canViewInternal ? p.CostPrice : 0m,
                SellingPrice = p.SellingPrice,
                ImageUrl = p.ImageUrl,
                CategoryId = p.CategoryId,
                CategoryName = p.Category != null
                    ? p.Category.Name
                    : string.Empty,
                SupplierId = p.SupplierId,
                SupplierName = p.Supplier != null
                    ? p.Supplier.Name
                    : null,
                Status = p.Status,
                ExpiryDate = p.ExpiryDate,
                CreatedAt = p.CreatedAt,
                UpdatedAt = p.UpdatedAt
            })
            .ToListAsync();

        return Ok(
            PagedResponse<ProductDto>.Create(
                items,
                total,
                page,
                pageSize
            )
        );
    }

    // Lấy danh sách sản phẩm theo tập IDs cho ReportService (tối đa 200 id)
    [InternalOrRoles(RoleConstants.Admin)]
    [HttpGet("by-ids")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<List<ProductDto>>>> GetProductsByIds([FromQuery] string? ids)
    {
        if (string.IsNullOrWhiteSpace(ids))
        {
            return Ok(ApiResponse<List<ProductDto>>.Ok(new List<ProductDto>()));
        }

        var parsedIds = new List<int>();
        foreach (var part in ids.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!int.TryParse(part, out var id) || id <= 0)
            {
                return BadRequest(ApiResponse<List<ProductDto>>.Fail($"Mã sản phẩm '{part}' không hợp lệ."));
            }
            parsedIds.Add(id);
        }

        var distinctIds = parsedIds.Distinct().ToList();
        if (distinctIds.Count > 200)
        {
            return BadRequest(ApiResponse<List<ProductDto>>.Fail("Chỉ hỗ trợ tối đa 200 mã sản phẩm mỗi lần truy vấn."));
        }

        var canViewInternal = CanViewInternalFields();
        var items = await _context.Products
            .AsNoTracking()
            .Include(p => p.Category)
            .Include(p => p.Supplier)
            .Where(p => distinctIds.Contains(p.Id))
            .Select(p => new ProductDto
            {
                Id = p.Id,
                Barcode = p.Barcode,
                Sku = p.Sku,
                Name = p.Name,
                Description = p.Description,
                Unit = p.Unit,
                CostPrice = canViewInternal ? p.CostPrice : 0m,
                SellingPrice = p.SellingPrice,
                ImageUrl = p.ImageUrl,
                CategoryId = p.CategoryId,
                CategoryName = p.Category != null ? p.Category.Name : string.Empty,
                SupplierId = p.SupplierId,
                SupplierName = p.Supplier != null ? p.Supplier.Name : null,
                Status = p.Status,
                ExpiryDate = p.ExpiryDate,
                CreatedAt = p.CreatedAt,
                UpdatedAt = p.UpdatedAt
            })
            .ToListAsync();

        return Ok(ApiResponse<List<ProductDto>>.Ok(items));
    }

    // ==========================================
    // 2. LẤY DANH SÁCH DANH MỤC
    // GET: api/Products/categories
    // ==========================================
    [HttpGet("categories")]
    [AllowAnonymous]
    public async Task<ActionResult<List<CategoryDto>>> GetCategories()
    {
        var categories = await _context.Categories
            .OrderBy(c => c.Id)
            .Select(c => new CategoryDto
            {
                Id = c.Id,
                Name = c.Name,
                Description = c.Description
            })
            .ToListAsync();

        return Ok(categories);
    }

    // ==========================================
    // 3. LẤY CHI TIẾT SẢN PHẨM
    // GET: api/Products/1
    // ==========================================
    [HttpGet("{id:int}")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<ProductDto>>> GetProductById(int id)
    {
        var product = await _context.Products
            .Include(p => p.Category)
            .Include(p => p.Supplier)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (product == null)
        {
            return NotFound(
                ApiResponse<ProductDto>.Fail(
                    "Không tìm thấy sản phẩm."
                )
            );
        }

        var dto = MapToProductDto(product, CanViewInternalFields());

        return Ok(ApiResponse<ProductDto>.Ok(dto));
    }

    // ==========================================
    // 4. TÌM SẢN PHẨM THEO BARCODE
    // GET: api/Products/barcode/8934673123456
    // ==========================================
    [HttpGet("barcode/{barcode}")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<ProductDto>>> GetProductByBarcode(
        string barcode)
    {
        var product = await _context.Products
            .Include(p => p.Category)
            .Include(p => p.Supplier)
            .FirstOrDefaultAsync(p => p.Barcode == barcode.Trim());

        if (product == null)
        {
            return NotFound(
                ApiResponse<ProductDto>.Fail(
                    $"Không tìm thấy sản phẩm với mã barcode: {barcode}"
                )
            );
        }

        var dto = MapToProductDto(product, CanViewInternalFields());

        return Ok(ApiResponse<ProductDto>.Ok(dto));
    }

    // ==========================================
    // 5. THÊM SẢN PHẨM
    // POST: api/Products
    // ==========================================
    [HttpPost]
    [Authorize(Roles = "Admin,Stockkeeper")]
    public async Task<ActionResult<ApiResponse<ProductDto>>> CreateProduct(
        [FromBody] CreateProductDto dto)
    {
        var barcode = dto.Barcode.Trim();

        // Kiểm tra barcode trùng
        if (await _context.Products.AnyAsync(p => p.Barcode == barcode))
        {
            return BadRequest(
                ApiResponse<ProductDto>.Fail(
                    "Mã Barcode đã tồn tại trong hệ thống."
                )
            );
        }

        // Kiểm tra danh mục có tồn tại không
        var categoryExists = await _context.Categories
            .AnyAsync(c => c.Id == dto.CategoryId);

        if (!categoryExists)
        {
            return BadRequest(
                ApiResponse<ProductDto>.Fail(
                    "Danh mục sản phẩm không tồn tại."
                )
            );
        }

        // Kiểm tra nhà cung cấp nếu có
        if (dto.SupplierId.HasValue)
        {
            var supplierExists = await _context.Suppliers
                .AnyAsync(s => s.Id == dto.SupplierId.Value);

            if (!supplierExists)
            {
                return BadRequest(
                    ApiResponse<ProductDto>.Fail(
                        "Nhà cung cấp không tồn tại."
                    )
                );
            }
        }

        var product = new Product
        {
            Barcode = barcode,

            Sku = string.IsNullOrWhiteSpace(dto.Sku)
                ? $"SKU-{DateTime.UtcNow.Ticks % 1000000}"
                : dto.Sku.Trim(),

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

        // Lấy lại thông tin danh mục và nhà cung cấp
        await _context.Entry(product)
            .Reference(p => p.Category)
            .LoadAsync();

        await _context.Entry(product)
            .Reference(p => p.Supplier)
            .LoadAsync();

        var result = MapToProductDto(product);

        return CreatedAtAction(
            nameof(GetProductById),
            new { id = product.Id },
            ApiResponse<ProductDto>.Ok(
                result,
                "Tạo mới sản phẩm thành công."
            )
        );
    }

    // ==========================================
    // 6. CẬP NHẬT SẢN PHẨM
    // PUT: api/Products/1
    // ==========================================
    [HttpPut("{id:int}")]
    [Authorize(Roles = "Admin,Stockkeeper")]
    public async Task<ActionResult<ApiResponse<ProductDto>>> UpdateProduct(
        int id,
        [FromBody] UpdateProductDto dto)
    {
        var product = await _context.Products.FindAsync(id);

        if (product == null)
        {
            return NotFound(
                ApiResponse<ProductDto>.Fail(
                    "Không tìm thấy sản phẩm cần cập nhật."
                )
            );
        }

        // Kiểm tra Barcode trùng
        var barcode = dto.Barcode?.Trim();

        if (!string.IsNullOrWhiteSpace(barcode) &&
            barcode != product.Barcode)
        {
            var barcodeExists = await _context.Products
                .AnyAsync(p => p.Barcode == barcode && p.Id != id);

            if (barcodeExists)
            {
                return BadRequest(
                    ApiResponse<ProductDto>.Fail(
                        "Mã Barcode mới đã bị trùng với sản phẩm khác."
                    )
                );
            }

            product.Barcode = barcode;
        }

        // Kiểm tra danh mục
        var categoryExists = await _context.Categories
            .AnyAsync(c => c.Id == dto.CategoryId);

        if (!categoryExists)
        {
            return BadRequest(
                ApiResponse<ProductDto>.Fail(
                    "Danh mục sản phẩm không tồn tại."
                )
            );
        }

        // Kiểm tra nhà cung cấp
        if (dto.SupplierId.HasValue)
        {
            var supplierExists = await _context.Suppliers
                .AnyAsync(s => s.Id == dto.SupplierId.Value);

            if (!supplierExists)
            {
                return BadRequest(
                    ApiResponse<ProductDto>.Fail(
                        "Nhà cung cấp không tồn tại."
                    )
                );
            }
        }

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

        // Nạp lại thông tin liên quan
        await _context.Entry(product)
            .Reference(p => p.Category)
            .LoadAsync();

        await _context.Entry(product)
            .Reference(p => p.Supplier)
            .LoadAsync();

        var result = MapToProductDto(product);

        return Ok(
            ApiResponse<ProductDto>.Ok(
                result,
                "Cập nhật sản phẩm thành công."
            )
        );
    }

    // ==========================================
    // 7. THAY ĐỔI TRẠNG THÁI SẢN PHẨM
    // PATCH: api/Products/1/status
    // ==========================================
    [HttpPatch("{id:int}/status")]
    [Authorize(Roles = "Admin,Stockkeeper")]
    public async Task<ActionResult<ApiResponse<bool>>> ChangeStatus(
        int id,
        [FromBody] string status)
    {
        var product = await _context.Products.FindAsync(id);

        if (product == null)
        {
            return NotFound(
                ApiResponse<bool>.Fail(
                    "Không tìm thấy sản phẩm."
                )
            );
        }

        if (status != "Active" && status != "Inactive")
        {
            return BadRequest(
                ApiResponse<bool>.Fail(
                    "Trạng thái chỉ được phép là Active hoặc Inactive."
                )
            );
        }

        product.Status = status;
        product.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        return Ok(
            ApiResponse<bool>.Ok(
                true,
                $"Đã cập nhật trạng thái sản phẩm thành: {status}"
            )
        );
    }

    // ==========================================
    // 8. XÓA SẢN PHẨM
    // DELETE: api/Products/1
    // ==========================================
    [HttpDelete("{id:int}")]
    [Authorize(Roles = "Admin,Stockkeeper")]
    public async Task<ActionResult<ApiResponse<bool>>> DeleteProduct(
        int id)
    {
        var product = await _context.Products.FindAsync(id);

        if (product == null)
        {
            return NotFound(
                ApiResponse<bool>.Fail(
                    "Không tìm thấy sản phẩm cần xóa."
                )
            );
        }

        _context.Products.Remove(product);

        await _context.SaveChangesAsync();

        return Ok(
            ApiResponse<bool>.Ok(
                true,
                "Xóa sản phẩm thành công."
            )
        );
    }

    // ==========================================
    // HÀM CHUYỂN PRODUCT SANG PRODUCTDTO
    // ==========================================
    private static ProductDto MapToProductDto(Product product, bool canViewInternal = true)
    {
        return new ProductDto
        {
            Id = product.Id,
            Barcode = product.Barcode,
            Sku = product.Sku,
            Name = product.Name,
            Description = product.Description,
            Unit = product.Unit,
            CostPrice = canViewInternal ? product.CostPrice : 0m,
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
    }
}
