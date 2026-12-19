using InventoryService.Controllers;
using InventoryService.Data;
using InventoryService.DTOs;
using InventoryService.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniMart.Shared.Responses;
using Xunit;

namespace InventoryService.Tests;

public class InventoryReportsControllerTests
{
    private static InventoryDbContext CreateDbContext(string name) =>
        new(new DbContextOptionsBuilder<InventoryDbContext>().UseInMemoryDatabase(name).Options);

    [Fact]
    public async Task GetTransactionsReport_ShouldFilterByDateRangeInclusive_AndReturn400WhenInvalid()
    {
        await using var context = CreateDbContext(nameof(GetTransactionsReport_ShouldFilterByDateRangeInclusive_AndReturn400WhenInvalid));
        context.StockTransactions.AddRange(
            new StockTransaction { ProductId = 1, ProductName = "A", TransactionType = "Import", QuantityChange = 10, CreatedDate = new DateTime(2026, 12, 10, 23, 30, 0, DateTimeKind.Utc) },
            new StockTransaction { ProductId = 1, ProductName = "A", TransactionType = "Sale", QuantityChange = -2, CreatedDate = new DateTime(2026, 12, 11, 1, 0, 0, DateTimeKind.Utc) }
        );
        await context.SaveChangesAsync();

        var controller = new InventoryController(context);

        // fromDate > toDate -> 400
        var bad = await controller.GetTransactionsReport(
            fromDate: new DateTime(2026, 12, 12, 0, 0, 0, DateTimeKind.Utc),
            toDate: new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc));
        Assert.IsType<BadRequestObjectResult>(bad.Result);

        // toDate chỉ có phần ngày 2026-12-10 -> bao gồm cả 23:30 UTC ngày 2026-12-10
        var ok = await controller.GetTransactionsReport(
            fromDate: new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc),
            toDate: new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc),
            transactionType: "Import");

        var okObj = Assert.IsType<OkObjectResult>(ok.Result);
        var paged = Assert.IsType<PagedResponse<StockTransaction>>(okObj.Value);
        Assert.Equal(1, paged.TotalItems);
    }

    [Fact]
    public async Task GetStockReport_ShouldPaginateAndFilterLowStock()
    {
        await using var context = CreateDbContext(nameof(GetStockReport_ShouldPaginateAndFilterLowStock));
        context.Stocks.AddRange(
            new Stock { ProductId = 1, ProductName = "Ít hàng", Barcode = "001", Quantity = 2, MinStockLevel = 10 },
            new Stock { ProductId = 2, ProductName = "Đủ hàng", Barcode = "002", Quantity = 50, MinStockLevel = 10 }
        );
        await context.SaveChangesAsync();

        var controller = new InventoryController(context);
        var res = await controller.GetStockReport(lowStockOnly: true, page: 1, pageSize: 10);

        var okObj = Assert.IsType<OkObjectResult>(res.Result);
        var paged = Assert.IsType<PagedResponse<StockDto>>(okObj.Value);
        Assert.Equal(1, paged.TotalItems);
        Assert.Equal(1, paged.Data![0].ProductId);
    }
}
