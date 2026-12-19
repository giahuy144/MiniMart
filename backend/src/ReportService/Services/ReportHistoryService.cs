using System.Text.Json;
using MiniMart.Shared.Extensions;
using MiniMart.Shared.Responses;
using ReportService.DTOs;
using ReportService.Models;
using ReportService.Repositories;

namespace ReportService.Services;

/// <summary>
/// Ghi nhận lịch sử báo cáo (lỗi ghi chỉ log Warning, không làm hỏng báo cáo) và truy vấn phân trang.
/// </summary>
public class ReportHistoryService : IReportHistoryService
{
    private const int MaxParametersJsonLength = 1000;
    private readonly IReportHistoryRepository _repository;
    private readonly ILogger<ReportHistoryService> _logger;

    public ReportHistoryService(
        IReportHistoryRepository repository,
        ILogger<ReportHistoryService> logger)
    {
        _repository = repository;
        _logger = logger;
    }

    public async Task RecordSafeAsync(
        string reportType,
        ReportQueryDto query,
        string userId,
        string userName,
        bool isExport,
        string status,
        int? rowCount,
        CancellationToken ct = default)
    {
        try
        {
            var normalizedParams = new
            {
                fromDate = query.FromDate?.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ"),
                toDate = query.ToDate?.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ"),
                groupBy = query.GroupBy?.Trim().ToLowerInvariant(),
                top = query.Top,
                categoryId = query.CategoryId,
                lowStockOnly = query.LowStockOnly,
                search = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim(),
                page = query.Page,
                pageSize = query.PageSize
            };

            var json = JsonSerializer.Serialize(normalizedParams);
            if (json.Length > MaxParametersJsonLength)
            {
                json = json[..MaxParametersJsonLength];
            }

            var history = new ReportHistory
            {
                ReportType = reportType.Trim().ToLowerInvariant(),
                ParametersJson = json,
                CreatedByUserId = string.IsNullOrWhiteSpace(userId) ? "unknown" : userId.Trim(),
                CreatedByName = string.IsNullOrWhiteSpace(userName) ? "Admin" : userName.Trim(),
                CreatedAtUtc = DateTime.UtcNow,
                IsExport = isExport,
                Status = status,
                RowCount = rowCount
            };

            await _repository.AddAsync(history, ct);
            await _repository.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            // Lỗi ghi lịch sử không được làm hỏng kết quả báo cáo/xuất file
            _logger.LogWarning(ex, "Không thể ghi ReportHistories cho ReportType={ReportType}, User={User}", reportType, userName);
        }
    }

    public async Task<PagedResponse<ReportHistoryDto>> GetHistoriesAsync(
        string? reportType,
        DateTime? fromDate,
        DateTime? toDate,
        string? createdBy,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        DateRangeHelper.TryNormalizeUtcRange(fromDate, toDate, out var fromUtc, out var toExclusiveUtc, out _);

        var normalizedPage = Math.Max(1, page);
        var normalizedPageSize = Math.Clamp(pageSize, 1, 100);

        var (items, totalItems) = await _repository.GetPagedAsync(
            reportType, fromUtc, toExclusiveUtc, createdBy, normalizedPage, normalizedPageSize, ct);

        var dtos = items.Select(h => new ReportHistoryDto
        {
            Id = h.Id,
            ReportType = h.ReportType,
            ParametersJson = h.ParametersJson,
            CreatedByUserId = h.CreatedByUserId,
            CreatedByName = h.CreatedByName,
            CreatedAtUtc = h.CreatedAtUtc,
            IsExport = h.IsExport,
            Status = h.Status,
            RowCount = h.RowCount
        }).ToList();

        return PagedResponse<ReportHistoryDto>.Create(dtos, totalItems, normalizedPage, normalizedPageSize);
    }
}
