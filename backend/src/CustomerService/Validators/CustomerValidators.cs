using CustomerService.DTOs;
using FluentValidation;

namespace CustomerService.Validators;

/// <summary>
/// Kiểm tra dữ liệu đầu vào khi tạo khách hàng.
/// </summary>
public class CreateCustomerDtoValidator : AbstractValidator<CreateCustomerDto>
{
    public CreateCustomerDtoValidator()
    {
        RuleFor(x => x.FullName)
            .NotEmpty().WithMessage("Họ tên khách hàng không được để trống.")
            .MaximumLength(150).WithMessage("Họ tên tối đa 150 ký tự.");

        RuleFor(x => x.PhoneNumber)
            .MaximumLength(20).WithMessage("Số điện thoại tối đa 20 ký tự.")
            .Matches(@"^[0-9+\-\s]{8,20}$").WithMessage("Số điện thoại không đúng định dạng.")
            .When(x => !string.IsNullOrWhiteSpace(x.PhoneNumber));

        RuleFor(x => x.Email)
            .EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email))
            .WithMessage("Email không đúng định dạng.");

        RuleFor(x => x.Address)
            .MaximumLength(300).WithMessage("Địa chỉ tối đa 300 ký tự.");
    }
}

/// <summary>
/// Kiểm tra dữ liệu đầu vào khi cập nhật hồ sơ khách hàng.
/// </summary>
public class UpdateCustomerDtoValidator : AbstractValidator<UpdateCustomerDto>
{
    public UpdateCustomerDtoValidator()
    {
        RuleFor(x => x.FullName)
            .NotEmpty().WithMessage("Họ tên khách hàng không được để trống.")
            .MaximumLength(150).WithMessage("Họ tên tối đa 150 ký tự.");

        RuleFor(x => x.PhoneNumber)
            .MaximumLength(20).WithMessage("Số điện thoại tối đa 20 ký tự.")
            .Matches(@"^[0-9+\-\s]{8,20}$").WithMessage("Số điện thoại không đúng định dạng.")
            .When(x => !string.IsNullOrWhiteSpace(x.PhoneNumber));

        RuleFor(x => x.Email)
            .EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email))
            .WithMessage("Email không đúng định dạng.");
    }
}

/// <summary>
/// Kiểm tra dữ liệu đầu vào khi cộng điểm.
/// </summary>
public class AddPointsRequestDtoValidator : AbstractValidator<AddPointsRequestDto>
{
    public AddPointsRequestDtoValidator()
    {
        RuleFor(x => x.OrderId)
            .NotEmpty().WithMessage("Mã đơn hàng không được để trống.")
            .MaximumLength(50).WithMessage("Mã đơn hàng tối đa 50 ký tự.");

        RuleFor(x => x.OrderTotal)
            .GreaterThanOrEqualTo(0).WithMessage("Tổng tiền đơn hàng phải lớn hơn hoặc bằng 0.");

        RuleFor(x => x.CustomPoints)
            .GreaterThanOrEqualTo(0).When(x => x.CustomPoints.HasValue)
            .WithMessage("Số điểm tùy chỉnh không được âm.");
    }
}

/// <summary>
/// Kiểm tra dữ liệu đầu vào khi hoàn điểm.
/// </summary>
public class RollbackPointsRequestDtoValidator : AbstractValidator<RollbackPointsRequestDto>
{
    public RollbackPointsRequestDtoValidator()
    {
        RuleFor(x => x.OrderId)
            .NotEmpty().WithMessage("Mã đơn hàng không được để trống.")
            .MaximumLength(50).WithMessage("Mã đơn hàng tối đa 50 ký tự.");
    }
}

/// <summary>
/// Kiểm tra dữ liệu đầu vào khi đổi điểm giảm giá.
/// </summary>
public class RedeemPointsRequestDtoValidator : AbstractValidator<RedeemPointsRequestDto>
{
    public RedeemPointsRequestDtoValidator()
    {
        RuleFor(x => x.OrderId)
            .NotEmpty().WithMessage("Mã đơn hàng không được để trống.")
            .MaximumLength(50).WithMessage("Mã đơn hàng tối đa 50 ký tự.");

        RuleFor(x => x.Points)
            .GreaterThan(0).WithMessage("Số điểm muốn đổi phải lớn hơn 0.");

        RuleFor(x => x.OrderTotal)
            .GreaterThan(0).WithMessage("Giá trị đơn hàng phải lớn hơn 0.");
    }
}

/// <summary>
/// Kiểm tra dữ liệu đầu vào khi bật/tắt trạng thái khách hàng.
/// </summary>
public class UpdateCustomerStatusDtoValidator : AbstractValidator<UpdateCustomerStatusDto>
{
    public UpdateCustomerStatusDtoValidator()
    {
        RuleFor(x => x.IsActive)
            .NotNull().WithMessage("Trạng thái isActive là bắt buộc.");
    }
}
