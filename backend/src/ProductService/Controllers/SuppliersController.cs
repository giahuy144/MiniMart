using Microsoft.AspNetCore.Mvc;
using MiniMart.Shared.Responses;
using ProductService.DTOs;
using ProductService.Services;

namespace ProductService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class SuppliersController : ControllerBase
{
    private readonly ISupplierService _supplierService;

    public SuppliersController(ISupplierService supplierService)
    {
        _supplierService = supplierService;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<SupplierDto>>>> GetSuppliers()
    {
        var result = await _supplierService.GetSuppliersAsync();
        return Ok(result);
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<SupplierDto>>> CreateSupplier([FromBody] SupplierDto dto)
    {
        var result = await _supplierService.CreateSupplierAsync(dto);
        return result.Success ? Ok(result) : BadRequest(result);
    }
}