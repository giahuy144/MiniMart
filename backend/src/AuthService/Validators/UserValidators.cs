using AuthService.DTOs;
using FluentValidation;
using MiniMart.Shared.Constants;

namespace AuthService.Validators;

public class CreateUserDtoValidator : AbstractValidator<CreateUserDto>
{
    private static readonly string[] InternalRoles =
    {
        RoleConstants.Admin,
        RoleConstants.Cashier,
        RoleConstants.Stockkeeper,
        RoleConstants.PromotionManager
    };

    public CreateUserDtoValidator()
    {
        RuleFor(x => x.Username)
            .NotEmpty().WithMessage("Username không được để trống.")
            .Length(4, 50).WithMessage("Username phải có từ 4 đến 50 ký tự.")
            .Matches(ValidationRules.UsernamePattern)
            .WithMessage("Username chỉ được chứa chữ cái không dấu, chữ số và dấu gạch dưới.");

        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Email không được để trống.")
            .MaximumLength(254).WithMessage("Email tối đa 254 ký tự.")
            .Matches(ValidationRules.EmailPattern).WithMessage("Email không đúng định dạng.");

        RuleFor(x => x.FullName)
            .NotEmpty().WithMessage("Họ tên không được để trống.")
            .MaximumLength(150).WithMessage("Họ tên tối đa 150 ký tự.");

        RuleFor(x => x.PhoneNumber)
            .Matches(ValidationRules.PhonePattern)
            .When(x => !string.IsNullOrWhiteSpace(x.PhoneNumber))
            .WithMessage("Số điện thoại không đúng định dạng (ví dụ: 0901234567 hoặc +84901234567).");

        RuleFor(x => x.Password).StrongPassword();

        RuleFor(x => x.Role)
            .NotEmpty().WithMessage("Vai trò không được để trống.")
            .Must(r => InternalRoles.Contains(r, StringComparer.OrdinalIgnoreCase))
            .WithMessage("Vai trò nội bộ phải là Admin, Cashier, Stockkeeper hoặc PromotionManager.");
    }
}

public class UpdateUserRoleDtoValidator : AbstractValidator<UpdateUserRoleDto>
{
    private static readonly string[] AllRoles =
    {
        RoleConstants.Admin,
        RoleConstants.Cashier,
        RoleConstants.Stockkeeper,
        RoleConstants.Customer,
        RoleConstants.PromotionManager
    };

    public UpdateUserRoleDtoValidator()
    {
        RuleFor(x => x.Role)
            .NotEmpty().WithMessage("Vai trò không được để trống.")
            .Must(r => AllRoles.Contains(r, StringComparer.OrdinalIgnoreCase))
            .WithMessage("Vai trò không hợp lệ. Chỉ chấp nhận Admin, Cashier, Stockkeeper, PromotionManager hoặc Customer.");
    }
}
