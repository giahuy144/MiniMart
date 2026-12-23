using CustomerService.Data;
using CustomerService.DTOs;
using CustomerService.Models;
using Microsoft.EntityFrameworkCore;

namespace CustomerService.Services;

public sealed class CustomerNotificationService : ICustomerNotificationService
{
    private static readonly TimeSpan BusinessUtcOffset = TimeSpan.FromHours(7);
    private readonly CustomerDbContext _dbContext;

    public CustomerNotificationService(CustomerDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<CustomerNotificationDto>?> GetForUserAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var customerId = await _dbContext.Customers
            .AsNoTracking()
            .Where(customer => customer.UserId == userId)
            .Select(customer => (int?)customer.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (!customerId.HasValue)
        {
            return null;
        }

        return await _dbContext.CustomerNotifications
            .AsNoTracking()
            .Where(notification => notification.CustomerId == customerId.Value)
            .OrderByDescending(notification => notification.CreatedAt)
            .ThenByDescending(notification => notification.Id)
            .Select(notification => new CustomerNotificationDto(
                notification.Id,
                notification.BatchId,
                notification.ProductId,
                notification.BatchCode,
                notification.ExpiryDate,
                notification.DiscountPercent,
                notification.Title,
                notification.Message,
                notification.IsRead,
                notification.CreatedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> MarkAsReadAsync(
        Guid userId,
        int notificationId,
        CancellationToken cancellationToken)
    {
        var notification = await (
                from item in _dbContext.CustomerNotifications
                join customer in _dbContext.Customers on item.CustomerId equals customer.Id
                where item.Id == notificationId && customer.UserId == userId
                select item)
            .FirstOrDefaultAsync(cancellationToken);

        if (notification is null)
        {
            return false;
        }

        if (!notification.IsRead)
        {
            notification.IsRead = true;
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        return true;
    }

    public async Task<ExpiryOfferResultDto> CreateExpiryOfferAsync(
        ExpiryOfferRequestDto request,
        CancellationToken cancellationToken)
    {
        var customers = await _dbContext.Customers
            .AsNoTracking()
            .Where(customer => customer.IsActive && customer.UserId.HasValue)
            .Select(customer => new { customer.Id })
            .ToListAsync(cancellationToken);

        if (customers.Count == 0)
        {
            return new ExpiryOfferResultDto(0, 0);
        }

        var customerIds = customers.Select(customer => customer.Id).ToList();
        var existingCustomerIds = await _dbContext.CustomerNotifications
            .Where(notification =>
                notification.BatchId == request.BatchId &&
                customerIds.Contains(notification.CustomerId))
            .Select(notification => notification.CustomerId)
            .ToListAsync(cancellationToken);
        var existing = existingCustomerIds.ToHashSet();
        var expiryDate = request.ExpiryDate!.Value;
        var businessExpiryDate = expiryDate.ToOffset(BusinessUtcOffset);
        var batchCode = request.BatchCode.Trim();
        var title = string.IsNullOrWhiteSpace(request.Title)
            ? $"Ưu đãi sắp hết hạn: {batchCode}"
            : request.Title.Trim();
        var message = string.IsNullOrWhiteSpace(request.Message)
            ? $"Sản phẩm #{request.ProductId}, lô {batchCode}, hạn dùng {businessExpiryDate:yyyy-MM-dd}, giảm giá {request.DiscountPercent:0.##}%."
            : request.Message.Trim();
        var createdAt = DateTimeOffset.UtcNow;
        var notifications = customers
            .Where(customer => !existing.Contains(customer.Id))
            .Select(customer => new CustomerNotification
            {
                CustomerId = customer.Id,
                BatchId = request.BatchId,
                ProductId = request.ProductId,
                BatchCode = batchCode,
                ExpiryDate = expiryDate,
                DiscountPercent = request.DiscountPercent,
                Title = title,
                Message = message,
                CreatedAt = createdAt
            })
            .ToList();

        if (notifications.Count > 0)
        {
            _dbContext.CustomerNotifications.AddRange(notifications);
            try
            {
                await _dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                foreach (var notification in notifications)
                {
                    _dbContext.Entry(notification).State = EntityState.Detached;
                }

                var persistedCustomerIds = await _dbContext.CustomerNotifications
                    .AsNoTracking()
                    .Where(notification =>
                        notification.BatchId == request.BatchId &&
                        customerIds.Contains(notification.CustomerId))
                    .Select(notification => notification.CustomerId)
                    .ToListAsync(cancellationToken);
                if (customers.Any(customer => !persistedCustomerIds.Contains(customer.Id)))
                {
                    throw;
                }

                notifications.Clear();
            }
        }

        return new ExpiryOfferResultDto(customers.Count, notifications.Count);
    }
}
