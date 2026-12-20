using MiniMart.Shared.Responses;
using ProductService.DTOs;

namespace ProductService.Services;

public interface ISupplierService
{
    Task<ApiResponse<List<SupplierDto>>> GetSuppliersAsync();
    Task<ApiResponse<SupplierDto>> CreateSupplierAsync(SupplierDto dto);
}