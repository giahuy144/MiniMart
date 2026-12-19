using ReportService.Models;

namespace ReportService.Repositories;

/// <summary>
/// Giao diện truy xuất lịch sử truy vấn và xuất báo cáo.
/// </summary>
public interface IReportHistoryRepository
{
    Task AddAsync(ReportHistory history, CancellationToken ct = default);
    Task SaveChangesAsync(CancellationToken ct = default);
    Task<(List<ReportHistory> Items, int TotalItems)> GetPagedAsync(
        string? reportType,
        DateTime? fromUtc,
        DateTime? toExclusiveUtc,
        string? createdBy,
        int page,
        int pageSize,
        CancellationToken ct = default);
}
