using System.Security.Claims;
using Microsoft.AspNetCore.Http;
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

    private static ControllerContext CreateControllerContext(string? role = null)
    {
        var identity = role is null
            ? new ClaimsIdentity()
            : new ClaimsIdentity(new[] { new Claim(ClaimTypes.Role, role) }, "TestAuth");
        return new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
        };
    }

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

        // Anonymous: ẩn field nội bộ CostPrice (trả về 0)
        var anonController = new ProductsController(context)
        {
            ControllerContext = CreateControllerContext()
        };

        var anonOk = await anonController.GetProductsByIds("1,2");
        var anonOkObj = Assert.IsType<OkObjectResult>(anonOk.Result);
        var anonRes = Assert.IsType<ApiResponse<List<ProductDto>>>(anonOkObj.Value);
        Assert.Equal(2, anonRes.Data!.Count);
        Assert.All(anonRes.Data!, p => Assert.Equal("Đồ uống", p.CategoryName));
        Assert.All(anonRes.Data!, p => Assert.Equal(0m, p.CostPrice));

        // Admin: thấy field nội bộ CostPrice thật
        var adminController = new ProductsController(context)
        {
            ControllerContext = CreateControllerContext("Admin")
        };

        var adminOk = await adminController.GetProductsByIds("1,2");
        var adminOkObj = Assert.IsType<OkObjectResult>(adminOk.Result);
        var adminRes = Assert.IsType<ApiResponse<List<ProductDto>>>(adminOkObj.Value);
        Assert.Equal(2, adminRes.Data!.Count);
        Assert.Equal(5000m, adminRes.Data!.Single(p => p.Id == 1).CostPrice);
        Assert.Equal(8000m, adminRes.Data!.Single(p => p.Id == 2).CostPrice);

        // Vượt 200 id -> 400
        var overIds = string.Join(',', Enumerable.Range(1, 201));
        var bad = await anonController.GetProductsByIds(overIds);
        Assert.IsType<BadRequestObjectResult>(bad.Result);
    }
}
