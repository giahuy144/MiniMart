using FluentValidation;
using ReportService.DTOs;

namespace ReportService.Validators;

/// <summary>
/// Kiểm tra khoảng thời gian, groupBy và top khi truy vấn báo cáo.
/// </summary>
public class ReportQueryDtoValidator : AbstractValidator<ReportQueryDto>
{
    private static readonly string[] AllowedGroupBy = { "day", "week", "month", "year" };

    public ReportQueryDtoValidator()
    {
        RuleFor(x => x)
            .Must(x => !x.FromDate.HasValue || !x.ToDate.HasValue || x.FromDate.Value <= x.ToDate.Value)
            .WithMessage("Ngày bắt đầu (FromDate) không được lớn hơn ngày kết thúc (ToDate).");

        RuleFor(x => x)
            .Must(x =>
            {
                if (!x.FromDate.HasValue || !x.ToDate.HasValue) return true;
                return (x.ToDate.Value.Date - x.FromDate.Value.Date).TotalDays <= 366;
            })
            .WithMessage("Khoảng thời gian báo cáo tối đa là 366 ngày.");

        RuleFor(x => x.GroupBy)
            .Must(g => string.IsNullOrWhiteSpace(g) || AllowedGroupBy.Contains(g.Trim().ToLowerInvariant()))
            .WithMessage("Tham số groupBy chỉ hỗ trợ: day, week, month, year.");

        RuleFor(x => x.Top)
            .InclusiveBetween(1, 100)
            .WithMessage("Tham số top phải nằm trong khoảng từ 1 đến 100.");
    }
}
