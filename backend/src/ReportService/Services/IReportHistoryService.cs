using MiniMart.Shared.Responses;
using ReportService.DTOs;

namespace ReportService.Services;

/// <summary>
/// Giao diện ghi nhận và tra cứu lịch sử truy vấn báo cáo.
/// </summary>
public interface IReportHistoryService
{
    Task RecordSafeAsync(
        string reportType,
        ReportQueryDto query,
        string userId,
        string userName,
        bool isExport,
        string status,
        int? rowCount,
        CancellationToken ct = default);

    Task<PagedResponse<ReportHistoryDto>> GetHistoriesAsync(
        string? reportType,
        DateTime? fromDate,
        DateTime? toDate,
        string? createdBy,
        int page,
        int pageSize,
        CancellationToken ct = default);
}
