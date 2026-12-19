using System.ComponentModel.DataAnnotations;

namespace OrderService.DTOs;

public class CreateOrderItemDto
{
    [Required]
    public int ProductId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Số lượng phải lớn hơn 0")]
    public int Quantity { get; set; }
}

public class CreateOrderRequestDto
{
    public int? CustomerId { get; set; }
    public string? CustomerName { get; set; }
    public string? CustomerPhone { get; set; }
    public string? PromotionCode { get; set; }

    [RegularExpression("^(Cash|Banking|Card)$", ErrorMessage = "Phương thức thanh toán chỉ hỗ trợ Cash, Banking hoặc Card.")]
    public string PaymentMethod { get; set; } = "Cash";

    public int? RedeemPoints { get; set; }
    public string PaymentMethod { get; set; } = "Cash"; // Cash, Banking, Card
    public string Notes { get; set; } = string.Empty;

    [Required]
    [MinLength(1, ErrorMessage = "Đơn hàng phải có ít nhất 1 sản phẩm")]
    public List<CreateOrderItemDto> Items { get; set; } = new();
}

public class OrderDto
{
    public Guid Id { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public int? CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string CustomerPhone { get; set; } = string.Empty;
    public string CreatedBy { get; set; } = string.Empty;
    public decimal SubTotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public string PromotionCode { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string PaymentStatus { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public List<OrderDetailDto> Details { get; set; } = new();
    public List<PaymentDto> Payments { get; set; } = new();
}

public class OrderDetailDto
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public string Barcode { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
    public decimal TotalPrice { get; set; }
}

public class PaymentDto
{
    public int Id { get; set; }
    public string PaymentMethod { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string TransactionReference { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTime PaymentTime { get; set; }
}

public class CancelOrderRequestDto
{
    [Required(ErrorMessage = "Vui lòng nhập lý do hủy đơn.")]
    public string Reason { get; set; } = "Khách hàng yêu cầu hủy đơn";
}
}

public class RevenueStatDto
{
    public string Period { get; set; } = string.Empty;
    public int OrderCount { get; set; }
    public decimal GrossAmount { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal Revenue { get; set; }
}

public class BestSellingStatDto
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public int QuantitySold { get; set; }
    public decimal Revenue { get; set; }
    public decimal? CostAmount { get; set; }
}

public class CustomerOrderStatItemDto
{
    public int CustomerId { get; set; }
    public int OrderCount { get; set; }
    public decimal TotalPaid { get; set; }
}

public class CustomerOrderStatsResponseDto
{
    public int WalkInOrderCount { get; set; }
    public List<CustomerOrderStatItemDto> Customers { get; set; } = new();
}
