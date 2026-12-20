using MiniMart.Shared.Responses;
using ProductService.DTOs;

namespace ProductService.Services;

public interface IProductService
{
    Task<PagedResponse<ProductDto>> GetProductsAsync(string? search, int? categoryId, string? status, int page, int pageSize);
    Task<List<CategoryDto>> GetCategoriesAsync();
    Task<ApiResponse<ProductDto>> GetProductByIdAsync(int id);
    Task<ApiResponse<ProductDto>> GetProductByBarcodeAsync(string barcode);
    Task<ApiResponse<ProductDto>> CreateProductAsync(CreateProductDto dto);
    Task<ApiResponse<ProductDto>> UpdateProductAsync(int id, UpdateProductDto dto);
    Task<ApiResponse<bool>> ChangeStatusAsync(int id, string status);
    Task<ApiResponse<bool>> DeleteProductAsync(int id);
}