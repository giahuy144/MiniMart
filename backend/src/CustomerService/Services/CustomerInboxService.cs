/*
 * Nghiệp vụ hộp thư khách hàng: xem danh sách phân trang, chi tiết, đếm chưa đọc,
 * đánh dấu đã đọc và hàm gửi thư dùng chung cho Admin lẫn các service nội bộ.
 */
using CustomerService.Data;
using CustomerService.DTOs;
using CustomerService.Models;
using Microsoft.EntityFrameworkCore;

namespace CustomerService.Services;

public interface ICustomerInboxService
{
    Task<PagedInboxResponseDto?> GetInboxAsync(Guid userId, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<int?> GetUnreadCountAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<CustomerInboxMessageDto?> GetMessageByIdAsync(Guid userId, int messageId, CancellationToken cancellationToken = default);
    Task<bool> MarkAsReadAsync(Guid userId, int messageId, CancellationToken cancellationToken = default);
    Task<int?> MarkAllAsReadAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<int> SendAsync(SendInboxMessageRequestDto request, CancellationToken cancellationToken = default);
    Task<PagedInboxHistoryResponseDto> GetSendHistoryAsync(int page, int pageSize, CancellationToken cancellationToken = default);
}

public sealed class CustomerInboxService : ICustomerInboxService
{
    private readonly CustomerDbContext _dbContext;

    public CustomerInboxService(CustomerDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<PagedInboxResponseDto?> GetInboxAsync(
        Guid userId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var customerId = await GetCustomerIdByUserIdAsync(userId, cancellationToken);
        if (customerId is null)
            return null;

        var safePage = Math.Max(1, page);
        var safePageSize = Math.Clamp(pageSize, 1, 50);

        var query = _dbContext.CustomerInboxMessages
            .AsNoTracking()
            .Where(m => m.CustomerId == customerId.Value);

        var totalCount = await query.CountAsync(cancellationToken);
        var unreadCount = await query.CountAsync(m => !m.IsRead, cancellationToken);

        var items = await query
            .OrderByDescending(m => m.CreatedAt)
            .ThenByDescending(m => m.Id)
            .Skip((safePage - 1) * safePageSize)
            .Take(safePageSize)
            .Select(m => MapToDto(m))
            .ToListAsync(cancellationToken);

        return new PagedInboxResponseDto
        {
            Items = items,
            Page = safePage,
            PageSize = safePageSize,
            TotalCount = totalCount,
            UnreadCount = unreadCount
        };
    }

    public async Task<int?> GetUnreadCountAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var customerId = await GetCustomerIdByUserIdAsync(userId, cancellationToken);
        if (customerId is null)
            return null;

        return await _dbContext.CustomerInboxMessages
            .AsNoTracking()
            .CountAsync(m => m.CustomerId == customerId.Value && !m.IsRead, cancellationToken);
    }

    public async Task<CustomerInboxMessageDto?> GetMessageByIdAsync(
        Guid userId,
        int messageId,
        CancellationToken cancellationToken = default)
    {
        var customerId = await GetCustomerIdByUserIdAsync(userId, cancellationToken);
        if (customerId is null)
            return null;

        // Lọc theo cả messageId và customerId để đảm bảo khách A không thể đọc thư của khách B.
        var message = await _dbContext.CustomerInboxMessages
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == messageId && m.CustomerId == customerId.Value, cancellationToken);

        return message is null ? null : MapToDto(message);
    }

    public async Task<bool> MarkAsReadAsync(
        Guid userId,
        int messageId,
        CancellationToken cancellationToken = default)
    {
        var customerId = await GetCustomerIdByUserIdAsync(userId, cancellationToken);
        if (customerId is null)
            return false;

        var message = await _dbContext.CustomerInboxMessages
            .FirstOrDefaultAsync(m => m.Id == messageId && m.CustomerId == customerId.Value, cancellationToken);

        if (message is null)
            return false;

        if (!message.IsRead)
        {
            message.IsRead = true;
            message.ReadAt = DateTime.UtcNow;
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        return true;
    }

    public async Task<int?> MarkAllAsReadAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var customerId = await GetCustomerIdByUserIdAsync(userId, cancellationToken);
        if (customerId is null)
            return null;

        var unreadMessages = await _dbContext.CustomerInboxMessages
            .Where(m => m.CustomerId == customerId.Value && !m.IsRead)
            .ToListAsync(cancellationToken);

        if (unreadMessages.Count == 0)
            return 0;

        var now = DateTime.UtcNow;
        foreach (var message in unreadMessages)
        {
            message.IsRead = true;
            message.ReadAt = now;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return unreadMessages.Count;
    }

    public async Task<int> SendAsync(SendInboxMessageRequestDto request, CancellationToken cancellationToken = default)
    {
        var normalizedPromoCode = string.IsNullOrWhiteSpace(request.PromoCode)
            ? null
            : request.PromoCode.Trim().ToUpperInvariant();

        List<int> targetCustomerIds;

        if (string.Equals(request.TargetType, "Customer", StringComparison.OrdinalIgnoreCase))
        {
            var customer = await _dbContext.Customers
                .AsNoTracking()
                .Where(c => c.Id == request.CustomerId!.Value && c.IsActive)
                .Select(c => new { c.Id, c.UserId })
                .FirstOrDefaultAsync(cancellationToken);

            if (customer is null)
                throw new InvalidOperationException("Không tìm thấy khách hàng hoặc khách hàng đã ngừng hoạt động.");

            if (customer.UserId is null)
                throw new InvalidOperationException("Khách hàng chưa có tài khoản (UserId NULL), không thể gửi vào hộp thư. Gợi ý: hãy in phiếu giảm giá cho khách.");

            if (normalizedPromoCode is not null)
            {
                var alreadySent = await _dbContext.CustomerInboxMessages
                    .AsNoTracking()
                    .AnyAsync(m => m.CustomerId == customer.Id && m.PromoCode == normalizedPromoCode, cancellationToken);

                if (alreadySent)
                    throw new InvalidOperationException($"Khách hàng đã được gửi mã '{normalizedPromoCode}' trước đó. Không thể gửi trùng.");
            }

            targetCustomerIds = new List<int> { customer.Id };
        }
        else
        {
            IQueryable<Customer> targetQuery = _dbContext.Customers
                .AsNoTracking()
                .Where(c => c.IsActive && c.UserId != null);

            if (string.Equals(request.TargetType, "Tier", StringComparison.OrdinalIgnoreCase))
            {
                targetQuery = targetQuery.Where(c => c.Tier == request.Tier);
            }

            targetCustomerIds = await targetQuery
                .Select(c => c.Id)
                .ToListAsync(cancellationToken);

            if (normalizedPromoCode is not null && targetCustomerIds.Count > 0)
            {
                var alreadySentIds = await _dbContext.CustomerInboxMessages
                    .AsNoTracking()
                    .Where(m => targetCustomerIds.Contains(m.CustomerId) && m.PromoCode == normalizedPromoCode)
                    .Select(m => m.CustomerId)
                    .Distinct()
                    .ToListAsync(cancellationToken);

                targetCustomerIds = targetCustomerIds.Except(alreadySentIds).ToList();
            }
        }

        if (targetCustomerIds.Count == 0)
            return 0;

        var now = DateTime.UtcNow;
        var normalizedType = NormalizeType(request.Type);
        var messages = targetCustomerIds.Select(cid => new CustomerInboxMessage
        {
            CustomerId = cid,
            Type = normalizedType,
            Title = request.Title.Trim(),
            Content = request.Content.Trim(),
            PromoCode = normalizedPromoCode,
            ReferenceId = string.IsNullOrWhiteSpace(request.ReferenceId) ? null : request.ReferenceId.Trim(),
            SenderUserId = string.IsNullOrWhiteSpace(request.SenderUserId) ? null : request.SenderUserId.Trim(),
            SenderName = string.IsNullOrWhiteSpace(request.SenderName) ? null : request.SenderName.Trim(),
            SenderRole = string.IsNullOrWhiteSpace(request.SenderRole) ? null : request.SenderRole.Trim(),
            IsRead = false,
            CreatedAt = now
        }).ToList();

        await _dbContext.CustomerInboxMessages.AddRangeAsync(messages, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return messages.Count;
    }

    public async Task<PagedInboxHistoryResponseDto> GetSendHistoryAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var safePage = Math.Max(1, page);
        var safePageSize = Math.Clamp(pageSize, 1, 50);

        var query = _dbContext.CustomerInboxMessages
            .AsNoTracking()
            .Where(m => m.PromoCode != null || m.SenderUserId != null);

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(m => m.CreatedAt)
            .ThenByDescending(m => m.Id)
            .Skip((safePage - 1) * safePageSize)
            .Take(safePageSize)
            .Select(m => new InboxSendHistoryDto
            {
                Id = m.Id,
                CustomerId = m.CustomerId,
                CustomerName = m.Customer != null ? m.Customer.FullName : $"Khách #{m.CustomerId}",
                CustomerPhone = m.Customer != null ? m.Customer.PhoneNumber : string.Empty,
                Title = m.Title,
                PromoCode = m.PromoCode,
                SenderUserId = m.SenderUserId,
                SenderName = m.SenderName,
                SenderRole = m.SenderRole,
                CreatedAt = m.CreatedAt
            })
            .ToListAsync(cancellationToken);

        return new PagedInboxHistoryResponseDto
        {
            Items = items,
            Page = safePage,
            PageSize = safePageSize,
            TotalCount = totalCount
        };
    }

    private async Task<int?> GetCustomerIdByUserIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        var customer = await _dbContext.Customers
            .AsNoTracking()
            .Where(c => c.UserId == userId)
            .Select(c => new { c.Id })
            .FirstOrDefaultAsync(cancellationToken);

        return customer?.Id;
    }

    private static string NormalizeType(string type)
    {
        if (string.Equals(type, "Promotion", StringComparison.OrdinalIgnoreCase))
            return "Promotion";
        if (string.Equals(type, "Discount", StringComparison.OrdinalIgnoreCase))
            return "Discount";
        return "General";
    }

    private static CustomerInboxMessageDto MapToDto(CustomerInboxMessage m) => new()
    {
        Id = m.Id,
        CustomerId = m.CustomerId,
        Type = m.Type,
        Title = m.Title,
        Content = m.Content,
        PromoCode = m.PromoCode,
        ReferenceId = m.ReferenceId,
        SenderName = m.SenderName,
        SenderRole = m.SenderRole,
        IsRead = m.IsRead,
        ReadAt = m.ReadAt,
        CreatedAt = m.CreatedAt
    };
}
