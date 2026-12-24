/*
 * Kiểm thử tự động sinh mã vạch khi thêm sản phẩm mới mà không nhập Barcode.
 */
using Microsoft.EntityFrameworkCore;
using ProductService.Data;
using ProductService.DTOs;
using ProductService.Models;
using ProductService.Services;
using Xunit;

namespace ProductService.Tests;

public sealed class ProductBarcodeAutoGenTests
{
    [Fact]
    public async Task CreateProductAsync_WithoutBarcode_AutoGenerates13DigitBarcode()
    {
        var options = new DbContextOptionsBuilder<ProductDbContext>()
            .UseInMemoryDatabase($"ProductBarcodeTest_{Guid.NewGuid()}")
            .Options;

        await using var db = new ProductDbContext(options);
        db.Categories.Add(new Category { Id = 1, Name = "Đồ uống" });
        await db.SaveChangesAsync();

        var service = new ProductBusinessService(db);
        var result = await service.CreateProductAsync(new CreateProductDto
        {
            Name = "Nước suối test",
            Barcode = "",
            CategoryId = 1,
            Unit = "Chai",
            CostPrice = 3000,
            SellingPrice = 5000
        });

        Assert.True(result.Success);
        Assert.NotNull(result.Data);
        Assert.False(string.IsNullOrWhiteSpace(result.Data.Barcode));
        Assert.Equal(13, result.Data.Barcode.Length);
        Assert.StartsWith("893", result.Data.Barcode);
    }
}
