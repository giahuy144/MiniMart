/*
 * Bộ kiểm tra dữ liệu đầu vào cho API gửi thư hộp thư khách hàng.
 * Đảm bảo đúng đối tượng nhận (Customer/Tier/All) và loại thư hợp lệ trước khi xử lý.
 */
using CustomerService.DTOs;
using FluentValidation;

namespace CustomerService.Validators;

public sealed class SendInboxMessageValidator : AbstractValidator<SendInboxMessageRequestDto>
{
    private static readonly string[] ValidTargetTypes = { "Customer", "Tier", "All" };
    private static readonly string[] ValidTypes = { "General", "Promotion", "Discount" };
    private static readonly string[] ValidTiers = { "Thường", "Bạc", "Vàng", "Kim Cương" };

    public SendInboxMessageValidator()
    {
        RuleFor(x => x.TargetType)
            .NotEmpty().WithMessage("TargetType không được để trống.")
            .Must(t => ValidTargetTypes.Contains(t, StringComparer.OrdinalIgnoreCase))
            .WithMessage("TargetType phải là Customer, Tier hoặc All.");

        RuleFor(x => x.CustomerId)
            .NotNull().GreaterThan(0)
            .When(x => string.Equals(x.TargetType, "Customer", StringComparison.OrdinalIgnoreCase))
            .WithMessage("CustomerId phải lớn hơn 0 khi gửi cho một khách hàng.");

        RuleFor(x => x.Tier)
            .NotEmpty()
            .Must(t => t != null && ValidTiers.Contains(t))
            .When(x => string.Equals(x.TargetType, "Tier", StringComparison.OrdinalIgnoreCase))
            .WithMessage("Tier phải là một trong các hạng: Thường, Bạc, Vàng, Kim Cương.");

        RuleFor(x => x.Type)
            .NotEmpty().WithMessage("Loại thư không được để trống.")
            .Must(t => ValidTypes.Contains(t, StringComparer.OrdinalIgnoreCase))
            .WithMessage("Type phải là General, Promotion hoặc Discount.");

        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("Tiêu đề thư không được để trống.")
            .MaximumLength(200).WithMessage("Tiêu đề thư tối đa 200 ký tự.");

        RuleFor(x => x.Content)
            .NotEmpty().WithMessage("Nội dung thư không được để trống.")
            .MaximumLength(2000).WithMessage("Nội dung thư tối đa 2000 ký tự.");

        RuleFor(x => x.PromoCode)
            .MaximumLength(50).WithMessage("Mã khuyến mãi tối đa 50 ký tự.");

        RuleFor(x => x.ReferenceId)
            .MaximumLength(100).WithMessage("ReferenceId tối đa 100 ký tự.");
    }
}
