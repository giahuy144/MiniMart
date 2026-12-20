using Microsoft.EntityFrameworkCore;
using MiniMart.Shared.Responses;
using ProductService.Data;
using ProductService.DTOs;
using ProductService.Models;

namespace ProductService.Services;

public class CategoryService : ICategoryService
{
    private readonly ProductDbContext _context;

    public CategoryService(ProductDbContext context)
    {
        _context = context;
    }

    public async Task<ApiResponse<List<CategoryDto>>> GetCategoriesAsync()
    {
        var list = await _context.Categories
            .Select(c => new CategoryDto
            {
                Id = c.Id,
                Name = c.Name,
                Description = c.Description,
                ProductCount = c.Products.Count
            })
            .ToListAsync();

        return ApiResponse<List<CategoryDto>>.Ok(list);
    }

    public async Task<ApiResponse<CategoryDto>> CreateCategoryAsync(CategoryDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Name))
            return ApiResponse<CategoryDto>.Fail("Tên danh mục không được để trống.");

        var name = dto.Name.Trim();
        var exists = await _context.Categories.AnyAsync(c => c.Name.ToLower() == name.ToLower());

        if (exists)
            return ApiResponse<CategoryDto>.Fail("Danh mục đã tồn tại.");

        var category = new Category
        {
            Name = name,
            Description = dto.Description
        };

        _context.Categories.Add(category);
        await _context.SaveChangesAsync();

        var result = new CategoryDto
        {
            Id = category.Id,
            Name = category.Name,
            Description = category.Description,
            ProductCount = 0
        };

        return ApiResponse<CategoryDto>.Ok(result, "Thêm danh mục thành công.");
    }
}