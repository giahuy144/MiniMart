using Microsoft.EntityFrameworkCore;
using MiniMart.Shared.Responses;
using ProductService.Data;
using ProductService.DTOs;
using ProductService.Models;

namespace ProductService.Services;

public class SupplierService : ISupplierService
{
    private readonly ProductDbContext _context;

    public SupplierService(ProductDbContext context)
    {
        _context = context;
    }

    public async Task<ApiResponse<List<SupplierDto>>> GetSuppliersAsync()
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

        return ApiResponse<List<SupplierDto>>.Ok(list);
    }

    public async Task<ApiResponse<SupplierDto>> CreateSupplierAsync(SupplierDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Name))
            return ApiResponse<SupplierDto>.Fail("Tên nhà cung cấp không được để trống.");

        var supplier = new Supplier
        {
            Name = dto.Name.Trim(),
            ContactPerson = dto.ContactPerson,
            PhoneNumber = dto.PhoneNumber,
            Email = dto.Email,
            Address = dto.Address
        };

        _context.Suppliers.Add(supplier);
        await _context.SaveChangesAsync();

        dto.Id = supplier.Id;
        return ApiResponse<SupplierDto>.Ok(dto, "Thêm nhà cung cấp thành công.");
    }
}