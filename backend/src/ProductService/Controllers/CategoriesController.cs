
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniMart.Shared.Constants;
using MiniMart.Shared.Responses;
using ProductService.Data;
using ProductService.DTOs;
using ProductService.Models;

namespace ProductService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CategoriesController : ControllerBase
{
    private readonly ProductDbContext _context;

    public CategoriesController(ProductDbContext context)
    {
        _context = context;
    }

    // GET: api/Categories
    [HttpGet]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<List<CategoryDto>>>> GetCategories()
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

        return Ok(ApiResponse<List<CategoryDto>>.Ok(list));
    }

    // POST: api/Categories
    [HttpPost]
    [Authorize(Roles = "Admin,Stockkeeper")]
    public async Task<ActionResult<ApiResponse<CategoryDto>>> CreateCategory(
        [FromBody] CategoryDto dto)
    {
        // Kiểm tra tên danh mục
        if (string.IsNullOrWhiteSpace(dto.Name))
        {
            return BadRequest(
                ApiResponse<CategoryDto>.Fail("Tên danh mục không được để trống."));
        }

        var name = dto.Name.Trim();

        // Kiểm tra danh mục trùng tên
        var exists = await _context.Categories
            .AnyAsync(c => c.Name.ToLower() == name.ToLower());

        if (exists)
        {
            return BadRequest(
                ApiResponse<CategoryDto>.Fail("Danh mục đã tồn tại."));
        }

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

        return Ok(ApiResponse<CategoryDto>.Ok(
            result, "Thêm danh mục thành công."));
    }
}
