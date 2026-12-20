using MiniMart.Shared.Responses;
using ReportService.DTOs;

namespace ReportService.Services;

/// <summary>
/// Kết quả trả về từ tầng tổng hợp báo cáo kèm HTTP status code.
/// </summary>
public sealed record ReportServiceResult<T>(ApiResponse<ReportResult<T>> Body, int StatusCode = 200);

/// <summary>
/// Giao diện tổng hợp dữ liệu 5 loại báo cáo cho Admin.
/// </summary>
public interface IReportAnalyticsService
{
    Task<ReportServiceResult<RevenueReportDto>> GetRevenueReportAsync(ReportQueryDto query, CancellationToken ct = default);
    Task<ReportServiceResult<BestSellingReportDto>> GetBestSellingReportAsync(ReportQueryDto query, CancellationToken ct = default);
    Task<ReportServiceResult<InventoryReportDto>> GetInventoryReportAsync(ReportQueryDto query, CancellationToken ct = default);
    Task<ReportServiceResult<PromotionReportDto>> GetPromotionsReportAsync(ReportQueryDto query, CancellationToken ct = default);
    Task<ReportServiceResult<CustomerReportDto>> GetCustomersReportAsync(ReportQueryDto query, CancellationToken ct = default);
}
