using Microsoft.EntityFrameworkCore;
using ReportService.Data;
using ReportService.Models;

namespace ReportService.Repositories;

/// <summary>
/// Cài đặt lưu và truy vấn lịch sử báo cáo bằng EF Core.
/// </summary>
public class ReportHistoryRepository : IReportHistoryRepository
{
    private readonly ReportDbContext _context;

    public ReportHistoryRepository(ReportDbContext context)
    {
        _context = context;
    }

    public async Task AddAsync(ReportHistory history, CancellationToken ct = default) =>
        await _context.ReportHistories.AddAsync(history, ct);

    public Task SaveChangesAsync(CancellationToken ct = default) =>
        _context.SaveChangesAsync(ct);

    public async Task<(List<ReportHistory> Items, int TotalItems)> GetPagedAsync(
        string? reportType,
        DateTime? fromUtc,
        DateTime? toExclusiveUtc,
        string? createdBy,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var query = _context.ReportHistories.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(reportType))
        {
            var rt = reportType.Trim().ToLowerInvariant();
            query = query.Where(h => h.ReportType.ToLower() == rt);
        }

        if (fromUtc.HasValue)
        {
            query = query.Where(h => h.CreatedAtUtc >= fromUtc.Value);
        }

        if (toExclusiveUtc.HasValue)
        {
            query = query.Where(h => h.CreatedAtUtc < toExclusiveUtc.Value);
        }

        if (!string.IsNullOrWhiteSpace(createdBy))
        {
            var cb = createdBy.Trim().ToLowerInvariant();
            query = query.Where(h => h.CreatedByName.ToLower().Contains(cb) || h.CreatedByUserId.ToLower().Contains(cb));
        }

        var totalItems = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(h => h.CreatedAtUtc)
            .ThenByDescending(h => h.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalItems);
    }
}
