using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniMart.Shared.Responses;
using PromotionService.Controllers;
using PromotionService.Data;
using PromotionService.DTOs;
using PromotionService.Models;
using Xunit;

namespace PromotionService.Tests;

public class PromotionStatsControllerTests
{
    private static PromotionDbContext CreateDbContext(string name) =>
        new(new DbContextOptionsBuilder<PromotionDbContext>().UseInMemoryDatabase(name).Options);

    [Fact]
    public async Task GetUsageStats_ShouldCountUsedAndRevertedSeparately_AndValidateDates()
    {
        await using var context = CreateDbContext(nameof(GetUsageStats_ShouldCountUsedAndRevertedSeparately_AndValidateDates));
        var promo = new Promotion { Id = 1, Code = "SALE10", Name = "Giảm 10%" };
        context.Promotions.Add(promo);
        context.PromotionUsages.AddRange(
            new PromotionUsage { PromotionId = 1, OrderId = "ORD-1", DiscountAmount = 15000m, Status = "Used", UsedAt = new DateTime(2026, 12, 10, 10, 0, 0, DateTimeKind.Utc) },
            new PromotionUsage { PromotionId = 1, OrderId = "ORD-2", DiscountAmount = 20000m, Status = "Reverted", UsedAt = new DateTime(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc) }
        );
        await context.SaveChangesAsync();

        var controller = new PromotionsController(context);

        var bad = await controller.GetUsageStats(
            new DateTime(2026, 12, 12, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc));
        Assert.IsType<BadRequestObjectResult>(bad.Result);

        var ok = await controller.GetUsageStats(
            new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc));

        var okObj = Assert.IsType<OkObjectResult>(ok.Result);
        var res = Assert.IsType<ApiResponse<List<PromotionUsageStatDto>>>(okObj.Value);
        Assert.Single(res.Data!);
        Assert.Equal(1, res.Data![0].UsageCount);
        Assert.Equal(1, res.Data[0].RefundedCount);
        Assert.Equal(15000m, res.Data[0].TotalDiscount);
    }
}
