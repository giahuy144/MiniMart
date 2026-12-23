using CustomerService.DTOs;
using FluentValidation;

namespace CustomerService.Validators;

public sealed class ExpiryOfferRequestValidator : AbstractValidator<ExpiryOfferRequestDto>
{
    private static readonly TimeSpan BusinessUtcOffset = TimeSpan.FromHours(7);

    public ExpiryOfferRequestValidator()
    {
        RuleFor(request => request.BatchId).GreaterThan(0);
        RuleFor(request => request.ProductId).GreaterThan(0);
        RuleFor(request => request.BatchCode).NotEmpty().MaximumLength(80);
        RuleFor(request => request.ExpiryDate)
            .NotNull()
            .Must(BeWithinUrgentExpiryWindow)
            .WithMessage("ExpiryDate must be between 1 and 7 days from today.");
        RuleFor(request => request.DiscountPercent).GreaterThan(0).LessThanOrEqualTo(100);
        RuleFor(request => request.Title).MaximumLength(200);
        RuleFor(request => request.Message).MaximumLength(1000);
    }

    private static bool BeWithinUrgentExpiryWindow(DateTimeOffset? expiryDate)
    {
        if (!expiryDate.HasValue)
        {
            return false;
        }

        var today = DateTimeOffset.UtcNow.ToOffset(BusinessUtcOffset).Date;
        var expiryDay = expiryDate.Value.ToOffset(BusinessUtcOffset).Date;
        var daysUntilExpiry = (expiryDay - today).Days;
        return daysUntilExpiry is >= 1 and <= 7;
    }
}
