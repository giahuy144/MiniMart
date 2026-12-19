using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniMart.Shared.Responses;
using ProductService.Controllers;
using ProductService.Data;
using ProductService.DTOs;
using ProductService.Models;
using Xunit;

namespace ProductService.Tests;

public class ProductsBatchControllerTests
{
    private static ProductDbContext CreateDbContext(string name) =>
        new(new DbContextOptionsBuilder<ProductDbContext>().UseInMemoryDatabase(name).Options);

    [Fact]
    public async Task GetProductsByIds_ShouldReturnProducts_AndRejectOver200Ids()
    {
        await using var context = CreateDbContext(nameof(GetProductsByIds_ShouldReturnProducts_AndRejectOver200Ids));
        var cat = new Category { Id = 1, Name = "Đồ uống" };
        context.Categories.Add(cat);
        context.Products.AddRange(
            new Product { Id = 1, Barcode = "B1", Name = "SP 1", CategoryId = 1, CostPrice = 5000, SellingPrice = 10000, Status = "Active" },
            new Product { Id = 2, Barcode = "B2", Name = "SP 2", CategoryId = 1, CostPrice = 8000, SellingPrice = 15000, Status = "Active" }
        );
        await context.SaveChangesAsync();

        var controller = new ProductsController(context);

        var ok = await controller.GetProductsByIds("1,2");
        var okObj = Assert.IsType<OkObjectResult>(ok.Result);
        var res = Assert.IsType<ApiResponse<List<ProductDto>>>(okObj.Value);
        Assert.Equal(2, res.Data!.Count);
        Assert.All(res.Data!, p => Assert.Equal("Đồ uống", p.CategoryName));

        // Vượt 200 id -> 400
        var overIds = string.Join(',', Enumerable.Range(1, 201));
        var bad = await controller.GetProductsByIds(overIds);
        Assert.IsType<BadRequestObjectResult>(bad.Result);
    }
}
