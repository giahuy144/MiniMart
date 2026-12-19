namespace ReportService.Models;

/// <summary>
/// Lưu lịch sử truy vấn và xuất báo cáo của Admin.
/// </summary>
public class ReportHistory
{
    public long Id { get; set; }
    public string ReportType { get; set; } = string.Empty; // revenue | best-selling | inventory | promotions | customers
    public string ParametersJson { get; set; } = "{}";
    public string CreatedByUserId { get; set; } = string.Empty;
    public string CreatedByName { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public bool IsExport { get; set; }
    public string Status { get; set; } = "Success"; // Success | Partial | Failed
    public int? RowCount { get; set; }
}
