using Microsoft.EntityFrameworkCore;
using ProductService.Data;
using ProductService.DTOs;
using ProductService.Models;
using ProductService.Services;
using Xunit;

namespace PosBarcode.Tests;

public class ProductBarcodeTests
{
    private static ProductDbContext CreateDbContext(string name) =>
        new(new DbContextOptionsBuilder<ProductDbContext>().UseInMemoryDatabase(name).Options);

    [Fact]
    public async Task GetProductByBarcode_ShouldReturnProductWithExpiryDate_AndTrimBarcode()
    {
        await using var context = CreateDbContext(nameof(GetProductByBarcode_ShouldReturnProductWithExpiryDate_AndTrimBarcode));
        await context.Database.EnsureCreatedAsync();
        var expiry = new DateTime(2027, 6, 30, 0, 0, 0, DateTimeKind.Utc);
        context.Products.Add(new Product
        {
            Id = 101,
            Barcode = "8930000000101",
            Sku = "TEST-101",
            Name = "Sản phẩm test hạn dùng",
            Unit = "Hộp",
            CostPrice = 10000,
            SellingPrice = 15000,
            CategoryId = 1,
            Status = "Active",
            ExpiryDate = expiry
        });
        await context.SaveChangesAsync();

        var service = new ProductBusinessService(context);

        var found = await service.GetProductByBarcodeAsync("  8930000000101  ");

        Assert.True(found.Success, found.Message);
        Assert.NotNull(found.Data);
        Assert.Equal(101, found.Data!.Id);
        Assert.Equal("8930000000101", found.Data.Barcode);
        Assert.Equal(15000m, found.Data.SellingPrice);
        Assert.Equal(expiry, found.Data.ExpiryDate);

        var missing = await service.GetProductByBarcodeAsync("0000000000000");
        Assert.False(missing.Success);
        Assert.Null(missing.Data);
    }

    [Fact]
    public async Task CreateAndUpdateProduct_ShouldPersistExpiryDate()
    {
        await using var context = CreateDbContext(nameof(CreateAndUpdateProduct_ShouldPersistExpiryDate));
        await context.Database.EnsureCreatedAsync();
        var service = new ProductBusinessService(context);
        var expiry = new DateTime(2027, 12, 31, 0, 0, 0, DateTimeKind.Utc);

        var created = await service.CreateProductAsync(new CreateProductDto
        {
            Barcode = "8930000000102",
            Sku = "TEST-102",
            Name = "Sản phẩm mới",
            Unit = "Chai",
            CostPrice = 4000,
            SellingPrice = 7000,
            CategoryId = 1,
            ExpiryDate = expiry
        });

        Assert.True(created.Success, created.Message);
        Assert.Equal(expiry, created.Data!.ExpiryDate);

        var newExpiry = new DateTime(2028, 1, 15, 0, 0, 0, DateTimeKind.Utc);
        var updated = await service.UpdateProductAsync(created.Data.Id, new UpdateProductDto
        {
            Barcode = created.Data.Barcode,
            Sku = created.Data.Sku,
            Name = created.Data.Name,
            Unit = created.Data.Unit,
            CostPrice = 4000,
            SellingPrice = 7500,
            CategoryId = 1,
            Status = "Active",
            ExpiryDate = newExpiry
        });

        Assert.True(updated.Success);
        Assert.Equal(newExpiry, updated.Data!.ExpiryDate);
    }
}
