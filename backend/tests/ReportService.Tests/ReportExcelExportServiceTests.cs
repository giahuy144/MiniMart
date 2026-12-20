using ClosedXML.Excel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using MiniMart.Shared.Responses;
using Moq;
using ReportService.Controllers;
using ReportService.DTOs;
using ReportService.Services;
using ReportService.Validators;
using Xunit;

namespace ReportService.Tests;

public class ReportExcelExportServiceTests
{
    [Fact]
    public async Task ExportAsync_Revenue_ShouldContainHeaderMetadata_Totals_AndMatchDataRows()
    {
        var analyticsMock = new Mock<IReportAnalyticsService>();
        analyticsMock.Setup(s => s.GetRevenueReportAsync(It.IsAny<ReportQueryDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ReportServiceResult<RevenueReportDto>(ApiResponse<ReportResult<RevenueReportDto>>.Ok(
                new ReportResult<RevenueReportDto>
                {
                    FromDate = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc),
                    ToDate = new DateTime(2026, 12, 17, 0, 0, 0, DateTimeKind.Utc),
                    Data = new RevenueReportDto
                    {
                        TotalOrderCount = 3,
                        TotalGrossAmount = 210000m,
                        TotalDiscountAmount = 10000m,
                        TotalRevenue = 200000m,
                        EstimatedProfit = 80000m,
                        Items = new List<RevenuePeriodItemDto>
                        {
                            new() { Period = "2026-12-16", OrderCount = 2, GrossAmount = 120000m, DiscountAmount = 10000m, Revenue = 110000m },
                            new() { Period = "2026-12-17", OrderCount = 1, GrossAmount = 90000m, DiscountAmount = 0m, Revenue = 90000m }
                        }
                    }
                })));

        var exporter = new ReportExcelExportService(analyticsMock.Object, NullLogger<ReportExcelExportService>.Instance);
        var res = await exporter.ExportAsync("revenue", new ReportQueryDto(), "admin@minimart.vn");

        Assert.True(res.Success);
        Assert.Equal("bao-cao-revenue-20261201-20261217.xlsx", res.FileName);

        using var wb = new XLWorkbook(new MemoryStream(res.Content!));
        var ws = wb.Worksheet("Doanh thu");

        Assert.Equal("BÁO CÁO DOANH THU", ws.Cell(1, 1).GetString());
        Assert.Contains("Khoảng thời gian:", ws.Cell(2, 1).GetString());
        Assert.Contains("admin@minimart.vn", ws.Cell(3, 1).GetString());
        Assert.Contains("GMT+7", ws.Cell(4, 1).GetString());

        // Header ở dòng 6, 2 dòng dữ liệu ở dòng 7-8, Tổng cộng ở dòng 9
        Assert.Equal("Kỳ", ws.Cell(6, 1).GetString());
        Assert.Equal("2026-12-16", ws.Cell(7, 1).GetString());
        Assert.Equal("2026-12-17", ws.Cell(8, 1).GetString());
        Assert.Equal("Tổng cộng", ws.Cell(9, 1).GetString());
        Assert.Equal(200000, ws.Cell(9, 5).GetDouble());
    }

    [Fact]
    public async Task ExportAsync_BestSelling_ShouldPreventFormulaInjection()
    {
        var analyticsMock = new Mock<IReportAnalyticsService>();
        analyticsMock.Setup(s => s.GetBestSellingReportAsync(It.IsAny<ReportQueryDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ReportServiceResult<BestSellingReportDto>(ApiResponse<ReportResult<BestSellingReportDto>>.Ok(
                new ReportResult<BestSellingReportDto>
                {
                    FromDate = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc),
                    ToDate = new DateTime(2026, 12, 17, 0, 0, 0, DateTimeKind.Utc),
                    Data = new BestSellingReportDto
                    {
                        Items = new List<BestSellingProductDto>
                        {
                            new() { ProductId = 1, ProductName = "=1+1", CategoryName = "+SUM(A1:A2)", QuantitySold = 5, Revenue = 50000m }
                        }
                    }
                })));

        var exporter = new ReportExcelExportService(analyticsMock.Object, NullLogger<ReportExcelExportService>.Instance);
        var res = await exporter.ExportAsync("best-selling", new ReportQueryDto(), "Admin");

        using var wb = new XLWorkbook(new MemoryStream(res.Content!));
        var ws = wb.Worksheet("Sản phẩm bán chạy");
        var cellName = ws.Cell(7, 2);

        Assert.False(cellName.HasFormula);
        Assert.Equal(XLDataType.Text, cellName.DataType);
        Assert.Equal("=1+1", cellName.GetString());
    }

    [Fact]
    public async Task ExportAsync_InventoryOver5000Rows_ShouldTruncateAndAddWarning()
    {
        var analyticsMock = new Mock<IReportAnalyticsService>();
        analyticsMock.Setup(s => s.GetInventoryReportAsync(It.IsAny<ReportQueryDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ReportQueryDto q, CancellationToken _) =>
            {
                var stocks = q.PageSize > 1
                    ? Enumerable.Range(1, 100).Select(i => new StockItemReportDto { ProductId = (q.Page - 1) * 100 + i, ProductName = $"SP {i}", Quantity = 10 }).ToList()
                    : new List<StockItemReportDto>();
                var txs = q.TransactionPageSize > 1
                    ? new List<StockTransactionReportDto> { new() { Id = 1, ProductId = 1, ProductName = "SP 1", TransactionType = "Import", QuantityChange = 10 } }
                    : new List<StockTransactionReportDto>();

                return new ReportServiceResult<InventoryReportDto>(ApiResponse<ReportResult<InventoryReportDto>>.Ok(
                    new ReportResult<InventoryReportDto>
                    {
                        FromDate = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc),
                        ToDate = new DateTime(2026, 12, 17, 0, 0, 0, DateTimeKind.Utc),
                        Data = new InventoryReportDto
                        {
                            StockTotalItems = 5200,
                            Stocks = stocks,
                            TransactionTotalItems = 1,
                            Transactions = txs
                        }
                    }));
            });

        var exporter = new ReportExcelExportService(analyticsMock.Object, NullLogger<ReportExcelExportService>.Instance);
        var res = await exporter.ExportAsync("inventory", new ReportQueryDto(), "Admin");

        Assert.True(res.Success);
        using var wb = new XLWorkbook(new MemoryStream(res.Content!));
        var ws = wb.Worksheet("Tồn kho");

        // Có dòng cảnh báo vượt 5.000 dòng ở dòng 5
        Assert.Contains("5,000", ws.Cell(5, 1).GetString().Replace(".", ","));
        // Header ở dòng 7, 5000 dòng dữ liệu từ 8..5007, Tổng cộng ở dòng 5008
        Assert.Equal("Tổng cộng", ws.Cell(5008, 1).GetString());
    }

    [Fact]
    public async Task ExportExcel_ShouldReturn400ForInvalidTypeOrDates_And503WhenSourceFails()
    {
        var analyticsMock = new Mock<IReportAnalyticsService>();
        analyticsMock.Setup(s => s.GetRevenueReportAsync(It.IsAny<ReportQueryDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ReportServiceResult<RevenueReportDto>(
                ApiResponse<ReportResult<RevenueReportDto>>.Fail("Order lỗi"), 503));

        var exporter = new ReportExcelExportService(analyticsMock.Object, NullLogger<ReportExcelExportService>.Instance);
        var controller = new ReportsController(analyticsMock.Object, exporter, new ReportQueryDtoValidator());

        // 1. Type sai -> 400
        var badType = await exporter.ExportAsync("unknown", new ReportQueryDto(), "Admin");
        Assert.Equal(400, badType.StatusCode);

        // 2. Ngày sai -> 400 từ controller validator
        var badDates = await controller.ExportExcel("revenue", new ReportQueryDto
        {
            FromDate = new DateTime(2026, 12, 20, 0, 0, 0, DateTimeKind.Utc),
            ToDate = new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc)
        }, CancellationToken.None);
        Assert.IsType<BadRequestObjectResult>(badDates);

        // 3. Order lỗi -> 503
        var sourceFail = await exporter.ExportAsync("revenue", new ReportQueryDto(), "Admin");
        Assert.Equal(503, sourceFail.StatusCode);
    }
}
