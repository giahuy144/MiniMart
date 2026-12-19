using MiniMart.Shared.Responses;
using ReportService.DTOs;

namespace ReportService.Services;

/// <summary>
/// Kết quả xuất file Excel.
/// </summary>
public sealed record ExcelExportResult(
    bool Success,
    int StatusCode,
    byte[]? Content = null,
    string? FileName = null,
    ApiResponse<object>? ErrorBody = null);

/// <summary>
/// Giao diện xuất 5 loại báo cáo ra file Excel (.xlsx).
/// </summary>
public interface IReportExcelExportService
{
    Task<ExcelExportResult> ExportAsync(
        string? type,
        ReportQueryDto query,
        string createdBy,
        CancellationToken ct = default);
}
