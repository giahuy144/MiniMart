using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using MiniMart.Shared.Responses;
using Moq;
using ReportService.Controllers;
using ReportService.Data;
using ReportService.DTOs;
using ReportService.Models;
using ReportService.Repositories;
using ReportService.Services;
using ReportService.Validators;
using Xunit;

namespace ReportService.Tests;

public class ReportHistoryServiceTests
{
    private static ReportDbContext CreateDbContext(string name) =>
        new(new DbContextOptionsBuilder<ReportDbContext>().UseInMemoryDatabase(name).Options);

    [Fact]
    public async Task RecordSafeAndGetHistories_ShouldFilterAndPaginate_NewestFirst()
    {
        await using var context = CreateDbContext(nameof(RecordSafeAndGetHistories_ShouldFilterAndPaginate_NewestFirst));
        var service = new ReportHistoryService(new ReportHistoryRepository(context), NullLogger<ReportHistoryService>.Instance);

        await service.RecordSafeAsync("revenue", new ReportQueryDto { GroupBy = "day" }, "u1", "Admin A", false, "Success", 5);
        await Task.Delay(15);
        await service.RecordSafeAsync("inventory", new ReportQueryDto { LowStockOnly = true }, "u2", "Admin B", true, "Failed", null);

        var all = await service.GetHistoriesAsync(null, null, null, null, page: 1, pageSize: 10);
        Assert.Equal(2, all.TotalItems);
        Assert.Equal("inventory", all.Data![0].ReportType); // mới nhất trước
        Assert.True(all.Data[0].IsExport);
        Assert.Equal("Failed", all.Data[0].Status);

        var filtered = await service.GetHistoriesAsync("revenue", null, null, "Admin A", page: 1, pageSize: 10);
        Assert.Equal(1, filtered.TotalItems);
        Assert.Equal("u1", filtered.Data![0].CreatedByUserId);
    }

    [Fact]
    public async Task RecordSafeAsync_ShouldNotThrow_WhenRepositoryFails()
    {
        var mockRepo = new Mock<IReportHistoryRepository>();
        mockRepo.Setup(r => r.AddAsync(It.IsAny<ReportHistory>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("DB down"));

        var historyService = new ReportHistoryService(mockRepo.Object, NullLogger<ReportHistoryService>.Instance);
        var analyticsMock = new Mock<IReportAnalyticsService>();
        analyticsMock.Setup(a => a.GetRevenueReportAsync(It.IsAny<ReportQueryDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ReportServiceResult<RevenueReportDto>(ApiResponse<ReportResult<RevenueReportDto>>.Ok(
                new ReportResult<RevenueReportDto> { Data = new RevenueReportDto() })));

        var controller = new ReportsController(
            analyticsMock.Object,
            Mock.Of<IReportExcelExportService>(),
            new ReportQueryDtoValidator(),
            historyService);

        // Lỗi ghi lịch sử không được làm hỏng kết quả báo cáo
        var actionResult = await controller.GetRevenueReport(new ReportQueryDto(), CancellationToken.None);
        Assert.IsType<OkObjectResult>(actionResult.Result);
    }
}
