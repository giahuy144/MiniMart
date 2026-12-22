using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniMart.Shared.Responses;
using ProductService.Controllers;
using ProductService.Data;
using ProductService.DTOs;
using Xunit;

namespace ProductService.Tests;

public class SuppliersControllerTests
{
    private static ProductDbContext CreateDbContext(string name) =>
        new(new DbContextOptionsBuilder<ProductDbContext>().UseInMemoryDatabase(name).Options);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task CreateSupplier_ShouldReturnBadRequest_WhenNameIsMissingOrWhitespace(string? name)
    {
        await using var context = CreateDbContext($"{nameof(CreateSupplier_ShouldReturnBadRequest_WhenNameIsMissingOrWhitespace)}_{name?.Length ?? -1}");
        var controller = new SuppliersController(context);

        var result = await controller.CreateSupplier(new SupplierDto { Name = name ?? string.Empty });
        var bad = Assert.IsType<BadRequestObjectResult>(result.Result);
        var res = Assert.IsType<ApiResponse<SupplierDto>>(bad.Value);
        Assert.False(res.Success);
        Assert.Equal("Tên nhà cung cấp không được để trống.", res.Message);
    }

    [Fact]
    public async Task CreateSupplier_ShouldReturnBadRequest_WhenDtoIsNull()
    {
        await using var context = CreateDbContext(nameof(CreateSupplier_ShouldReturnBadRequest_WhenDtoIsNull));
        var controller = new SuppliersController(context);

        var result = await controller.CreateSupplier(null);
        var bad = Assert.IsType<BadRequestObjectResult>(result.Result);
        var res = Assert.IsType<ApiResponse<SupplierDto>>(bad.Value);
        Assert.False(res.Success);
        Assert.Equal("Tên nhà cung cấp không được để trống.", res.Message);
    }

    [Fact]
    public async Task CreateSupplier_ShouldReturnOkAndTrimName_WhenValid()
    {
        await using var context = CreateDbContext(nameof(CreateSupplier_ShouldReturnOkAndTrimName_WhenValid));
        var controller = new SuppliersController(context);

        var result = await controller.CreateSupplier(new SupplierDto
        {
            Name = "  Nhà cung cấp Demo  ",
            PhoneNumber = "0901234567"
        });
        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var res = Assert.IsType<ApiResponse<SupplierDto>>(ok.Value);
        Assert.True(res.Success);
        Assert.Equal("Thêm nhà cung cấp thành công.", res.Message);
        Assert.Equal("Nhà cung cấp Demo", res.Data!.Name);
        Assert.True(res.Data.Id > 0);

        var saved = await context.Suppliers.SingleAsync();
        Assert.Equal("Nhà cung cấp Demo", saved.Name);
    }
}
