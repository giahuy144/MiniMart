using MiniMart.Shared.Responses;
using ProductService.DTOs;

namespace ProductService.Services;

public interface ICategoryService
{
    Task<ApiResponse<List<CategoryDto>>> GetCategoriesAsync();
    Task<ApiResponse<CategoryDto>> CreateCategoryAsync(CategoryDto dto);
}