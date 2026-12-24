/*
 * Mô hình dữ liệu cho bảng CustomerInboxMessages trong minimart_dev_customer.
 * Lưu trữ các thư thông báo gửi tới khách hàng có tài khoản (UserId != null).
 */
namespace CustomerService.Models;

public class CustomerInboxMessage
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }

    /// <summary>
    /// Loại thư: General (thông báo chung), Promotion (khuyến mãi kèm mã), Discount (sản phẩm giảm giá).
    /// </summary>
    public string Type { get; set; } = "General";

    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string? PromoCode { get; set; }
    public string? ReferenceId { get; set; }
    public string? SenderUserId { get; set; }
    public string? SenderName { get; set; }
    public string? SenderRole { get; set; }
    public bool IsRead { get; set; } = false;
    public DateTime? ReadAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
