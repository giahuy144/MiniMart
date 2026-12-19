using System.Security.Claims;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniMart.Shared.Constants;
using MiniMart.Shared.Extensions;
using MiniMart.Shared.Responses;
using ReportService.DTOs;
using ReportService.Services;

namespace ReportService.Controllers;

[ApiController]
[Authorize(Roles = RoleConstants.Admin)]
[Route("api/[controller]")]
public class ReportsController : ControllerBase
{
    private readonly IReportAnalyticsService _reportService;
    private readonly IReportExcelExportService _excelExportService;
    private readonly IReportHistoryService? _historyService;
    private readonly IValidator<ReportQueryDto> _queryValidator;

    public ReportsController(
        IReportAnalyticsService reportService,
        IReportExcelExportService excelExportService,
        IValidator<ReportQueryDto> queryValidator,
        IReportHistoryService? historyService = null)
    {
        _reportService = reportService;
        _excelExportService = excelExportService;
        _queryValidator = queryValidator;
        _historyService = historyService;
    }

    [HttpGet("revenue")]
    public async Task<ActionResult<ApiResponse<ReportResult<RevenueReportDto>>>> GetRevenueReport(
        [FromQuery] ReportQueryDto query,
        CancellationToken ct)
    {
        var validation = await ValidateQueryAsync<RevenueReportDto>(query, ct);
        if (validation != null) return validation;

        var res = await _reportService.GetRevenueReportAsync(query, ct);
        await RecordHistoryAsync("revenue", query, isExport: false, res.StatusCode, res.Body.Data?.IsPartial == true, res.Body.Data?.Data?.Items.Count, ct);
        return ToActionResult(res);
    }

    [HttpGet("best-selling")]
    public async Task<ActionResult<ApiResponse<ReportResult<BestSellingReportDto>>>> GetBestSelling(
        [FromQuery] ReportQueryDto query,
        CancellationToken ct)
    {
        var validation = await ValidateQueryAsync<BestSellingReportDto>(query, ct);
        if (validation != null) return validation;

        var res = await _reportService.GetBestSellingReportAsync(query, ct);
        await RecordHistoryAsync("best-selling", query, isExport: false, res.StatusCode, res.Body.Data?.IsPartial == true, res.Body.Data?.Data?.Items.Count, ct);
        return ToActionResult(res);
    }

    [HttpGet("inventory")]
    public async Task<ActionResult<ApiResponse<ReportResult<InventoryReportDto>>>> GetInventoryReport(
        [FromQuery] ReportQueryDto query,
        CancellationToken ct)
    {
        var validation = await ValidateQueryAsync<InventoryReportDto>(query, ct);
        if (validation != null) return validation;

        var res = await _reportService.GetInventoryReportAsync(query, ct);
        await RecordHistoryAsync("inventory", query, isExport: false, res.StatusCode, res.Body.Data?.IsPartial == true, res.Body.Data?.Data?.Stocks.Count, ct);
        return ToActionResult(res);
    }

    [HttpGet("promotions")]
    public async Task<ActionResult<ApiResponse<ReportResult<PromotionReportDto>>>> GetPromotionsReport(
        [FromQuery] ReportQueryDto query,
        CancellationToken ct)
    {
        var validation = await ValidateQueryAsync<PromotionReportDto>(query, ct);
        if (validation != null) return validation;

        var res = await _reportService.GetPromotionsReportAsync(query, ct);
        await RecordHistoryAsync("promotions", query, isExport: false, res.StatusCode, res.Body.Data?.IsPartial == true, res.Body.Data?.Data?.Items.Count, ct);
        return ToActionResult(res);
    }

    [HttpGet("customers")]
    public async Task<ActionResult<ApiResponse<ReportResult<CustomerReportDto>>>> GetCustomersReport(
        [FromQuery] ReportQueryDto query,
        CancellationToken ct)
    {
        var validation = await ValidateQueryAsync<CustomerReportDto>(query, ct);
        if (validation != null) return validation;

        var res = await _reportService.GetCustomersReportAsync(query, ct);
        await RecordHistoryAsync("customers", query, isExport: false, res.StatusCode, res.Body.Data?.IsPartial == true, res.Body.Data?.Data?.TopCustomers.Count, ct);
        return ToActionResult(res);
    }

    [HttpGet("export/excel")]
    public async Task<IActionResult> ExportExcel(
        [FromQuery] string? type,
        [FromQuery] ReportQueryDto query,
        CancellationToken ct)
    {
        var validation = await _queryValidator.ValidateAsync(query, ct);
        if (!validation.IsValid)
        {
            return BadRequest(ApiResponse<object>.Fail(
                "Tham số truy vấn báo cáo không hợp lệ.",
                validation.Errors.Select(e => e.ErrorMessage).ToList()));
        }

        var (_, createdBy) = GetCurrentActor();
        var result = await _excelExportService.ExportAsync(type, query, createdBy, ct);
        var normalizedType = string.IsNullOrWhiteSpace(type) ? "unknown" : type.Trim().ToLowerInvariant();

        await RecordHistoryAsync(normalizedType, query, isExport: true, result.StatusCode, isPartial: false, rowCount: null, ct);

        if (!result.Success || result.Content == null)
        {
            return StatusCode(result.StatusCode, result.ErrorBody);
        }

        return File(
            result.Content,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            result.FileName);
    }

    [HttpGet("histories")]
    public async Task<ActionResult<PagedResponse<ReportHistoryDto>>> GetHistories(
        [FromQuery] string? reportType = null,
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null,
        [FromQuery] string? createdBy = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        if (!DateRangeHelper.TryNormalizeUtcRange(fromDate, toDate, out _, out _, out var dateError))
        {
            return BadRequest(ApiResponse<object>.Fail(dateError!));
        }

        if (_historyService == null)
        {
            return StatusCode(503, ApiResponse<object>.Fail("Dịch vụ lịch sử báo cáo chưa sẵn sàng."));
        }

        var result = await _historyService.GetHistoriesAsync(reportType, fromDate, toDate, createdBy, page, pageSize, ct);
        return Ok(result);
    }

    private async Task RecordHistoryAsync(
        string reportType,
        ReportQueryDto query,
        bool isExport,
        int statusCode,
        bool isPartial,
        int? rowCount,
        CancellationToken ct)
    {
        if (_historyService == null) return;

        var (userId, userName) = GetCurrentActor();
        var status = statusCode != 200
            ? "Failed"
            : isPartial ? "Partial" : "Success";

        await _historyService.RecordSafeAsync(reportType, query, userId, userName, isExport, status, rowCount, ct);
    }

    private (string UserId, string UserName) GetCurrentActor()
    {
        var userId = User?.FindFirstValue(ClaimTypes.NameIdentifier) ?? "unknown";
        var userName = User?.FindFirstValue(ClaimTypes.Name);
        if (string.IsNullOrWhiteSpace(userName))
        {
            userName = User?.FindFirstValue(ClaimTypes.Email) ?? "Admin";
        }
        return (userId, userName);
    }

    private async Task<ActionResult<ApiResponse<ReportResult<T>>>?> ValidateQueryAsync<T>(ReportQueryDto query, CancellationToken ct)
    {
        var validation = await _queryValidator.ValidateAsync(query, ct);
        if (!validation.IsValid)
        {
            return BadRequest(ApiResponse<ReportResult<T>>.Fail(
                "Tham số truy vấn báo cáo không hợp lệ.",
                validation.Errors.Select(e => e.ErrorMessage).ToList()));
        }

        return null;
    }

    private ActionResult<ApiResponse<ReportResult<T>>> ToActionResult<T>(ReportServiceResult<T> result) => result.StatusCode switch
    {
        200 => Ok(result.Body),
        400 => BadRequest(result.Body),
        503 => StatusCode(503, result.Body),
        _ => StatusCode(result.StatusCode, result.Body)
    };
}
