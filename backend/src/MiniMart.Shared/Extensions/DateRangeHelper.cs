namespace MiniMart.Shared.Extensions;

/// <summary>
/// Hỗ trợ chuẩn hóa và kiểm tra khoảng thời gian lọc theo chuẩn UTC.
/// </summary>
public static class DateRangeHelper
{
    /// <summary>
    /// Kiểm tra tính hợp lệ của khoảng ngày và chuyển về cận dưới (inclusive) & cận trên (exclusive) theo UTC.
    /// Nếu toDate chỉ có phần ngày (00:00:00), tự động mở rộng hết ngày đó (&lt; toDate.Date + 1 ngày).
    /// </summary>
    public static bool TryNormalizeUtcRange(
        DateTime? fromDate,
        DateTime? toDate,
        out DateTime? fromUtc,
        out DateTime? toExclusiveUtc,
        out string? errorMessage)
    {
        fromUtc = fromDate.HasValue ? EnsureUtc(fromDate.Value) : null;
        toExclusiveUtc = null;
        errorMessage = null;

        if (toDate.HasValue)
        {
            var normalizedTo = EnsureUtc(toDate.Value);
            toExclusiveUtc = normalizedTo.TimeOfDay == TimeSpan.Zero
                ? normalizedTo.Date.AddDays(1)
                : normalizedTo.AddTicks(1);
        }

        if (fromDate.HasValue && toDate.HasValue && EnsureUtc(fromDate.Value) > EnsureUtc(toDate.Value))
        {
            errorMessage = "Ngày bắt đầu (fromDate) không được lớn hơn ngày kết thúc (toDate).";
            return false;
        }

        return true;
    }

    private static DateTime EnsureUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };
}
