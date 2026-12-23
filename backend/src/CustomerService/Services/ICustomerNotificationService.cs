using CustomerService.DTOs;

namespace CustomerService.Services;

public interface ICustomerNotificationService
{
    Task<IReadOnlyList<CustomerNotificationDto>?> GetForUserAsync(Guid userId, CancellationToken cancellationToken);
    Task<bool> MarkAsReadAsync(Guid userId, int notificationId, CancellationToken cancellationToken);
    Task<ExpiryOfferResultDto> CreateExpiryOfferAsync(ExpiryOfferRequestDto request, CancellationToken cancellationToken);
}
