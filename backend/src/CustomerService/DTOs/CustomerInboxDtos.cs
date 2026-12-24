/*
 * Các DTO phục vụ API hộp thư khách hàng (xem danh sách phân trang, chi tiết, đếm chưa đọc, và gửi thư).
 */
namespace CustomerService.DTOs;

public sealed class CustomerInboxMessageDto
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public string Type { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string? PromoCode { get; set; }
    public string? ReferenceId { get; set; }
    public string? SenderName { get; set; }
    public string? SenderRole { get; set; }
    public bool IsRead { get; set; }
    public DateTime? ReadAt { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class PagedInboxResponseDto
{
    public IReadOnlyList<CustomerInboxMessageDto> Items { get; set; } = Array.Empty<CustomerInboxMessageDto>();
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }
    public int UnreadCount { get; set; }
}

public sealed class SendInboxMessageRequestDto
{
    /// <summary>
    /// Đối tượng nhận: Customer (1 khách), Tier (theo hạng), All (tất cả khách có tài khoản).
    /// </summary>
    public string TargetType { get; set; } = "Customer";
    public int? CustomerId { get; set; }
    public string? Tier { get; set; }

    /// <summary>
    /// Loại thư: General, Promotion, Discount.
    /// </summary>
    public string Type { get; set; } = "General";
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string? PromoCode { get; set; }
    public string? ReferenceId { get; set; }
    public string? SenderUserId { get; set; }
    public string? SenderName { get; set; }
    public string? SenderRole { get; set; }
}

public sealed class SendInboxMessageResponseDto
{
    public int SentCount { get; set; }
}

public sealed class InboxSendHistoryDto
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string CustomerPhone { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? PromoCode { get; set; }
    public string? SenderUserId { get; set; }
    public string? SenderName { get; set; }
    public string? SenderRole { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class PagedInboxHistoryResponseDto
{
    public IReadOnlyList<InboxSendHistoryDto> Items { get; set; } = Array.Empty<InboxSendHistoryDto>();
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }
}
