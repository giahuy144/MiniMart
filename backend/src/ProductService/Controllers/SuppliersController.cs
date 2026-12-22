using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniMart.Shared.Responses;
using ProductService.Data;
using ProductService.DTOs;
using ProductService.Models;

namespace ProductService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class SuppliersController : ControllerBase
{
    private readonly ProductDbContext _context;

    public SuppliersController(ProductDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<SupplierDto>>>> GetSuppliers()
    {
        var list = await _context.Suppliers
            .Select(s => new SupplierDto
            {
                Id = s.Id,
                Name = s.Name,
                ContactPerson = s.ContactPerson,
                PhoneNumber = s.PhoneNumber,
                Email = s.Email,
                Address = s.Address
            })
            .ToListAsync();

        return Ok(ApiResponse<List<SupplierDto>>.Ok(list));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<SupplierDto>>> CreateSupplier([FromBody] SupplierDto? dto)
    {
        if (dto == null || string.IsNullOrWhiteSpace(dto.Name))
        {
            return BadRequest(ApiResponse<SupplierDto>.Fail("Tên nhà cung cấp không được để trống."));
        }

        var trimmedName = dto.Name.Trim();
        var supplier = new Supplier
        {
            Name = trimmedName,
            ContactPerson = dto.ContactPerson,
            PhoneNumber = dto.PhoneNumber,
            Email = dto.Email,
            Address = dto.Address
        };

        _context.Suppliers.Add(supplier);
        await _context.SaveChangesAsync();

        dto.Id = supplier.Id;
        dto.Name = trimmedName;
        return Ok(ApiResponse<SupplierDto>.Ok(dto, "Thêm nhà cung cấp thành công."));
    }
}
