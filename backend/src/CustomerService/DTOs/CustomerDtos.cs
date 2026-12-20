using System.ComponentModel.DataAnnotations;

namespace CustomerService.DTOs;

public class CustomerDto
{
    public int Id { get; set; }
    public Guid? UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string Email { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public int Points { get; set; }
    public decimal TotalSpent { get; set; }
    public string Tier { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool AlreadyProcessed { get; set; }
}

public class CreateCustomerDto
{
    public Guid? UserId { get; set; }

    [Required]
    public string FullName { get; set; } = string.Empty;

    public string? PhoneNumber { get; set; }

    public string Email { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
}

public class UpdateCustomerDto
{
    public string FullName { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string Email { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
}

public class UpdateCustomerStatusDto
{
    // Nếu null sẽ tự động đảo trạng thái IsActive hiện tại
    public bool? IsActive { get; set; }
}

public class AddPointsRequestDto
{
    [Required]
    public string OrderId { get; set; } = string.Empty;

    /// <summary>
    /// Số tiền khách hàng thực trả (sau khuyến mãi và sau giảm giá đổi điểm).
    /// </summary>
    [Range(0, double.MaxValue)]
    public decimal OrderTotal { get; set; }

    public int? CustomPoints { get; set; }
}

public class DeductPointsRequestDto
{
    [Required]
    public string OrderId { get; set; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int PointsToDeduct { get; set; }
}

public class RollbackPointsRequestDto
{
    [Required]
    public string OrderId { get; set; } = string.Empty;

    public string Reason { get; set; } = "Order Cancelled";
    public decimal? OrderTotal { get; set; }
}

public class RedeemPointsRequestDto
{
    [Required]
    public string OrderId { get; set; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int Points { get; set; }

    [Range(0, double.MaxValue)]
    public decimal OrderTotal { get; set; }
}

public class RedeemPointsResponseDto
{
    public int CustomerId { get; set; }
    public string OrderId { get; set; } = string.Empty;
    public int PointsRedeemed { get; set; }
    public decimal DiscountAmount { get; set; }
    public int RemainingPoints { get; set; }
    public bool AlreadyProcessed { get; set; }
}

public class PointHistoryDto
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public int PointsChanged { get; set; }
    public int PointsBalanceAfter { get; set; }
    public string TransactionType { get; set; } = string.Empty;
    public string ReferenceId { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

public class CustomerOrderDto
{
    public Guid Id { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public int? CustomerId { get; set; }
    public decimal SubTotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public string PromotionCode { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string PaymentStatus { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

public class TierCountDto
{
    public string Tier { get; set; } = string.Empty;
    public int ActiveCount { get; set; }
    public int InactiveCount { get; set; }
    public int TotalCount => ActiveCount + InactiveCount;
}

public class CustomerTierStatsDto
{
    public int TotalCustomers { get; set; }
    public int ActiveCustomers { get; set; }
    public int InactiveCustomers { get; set; }
    public List<TierCountDto> Tiers { get; set; } = new();
}

public class CustomerLookupRequestDto
{
    public List<int> CustomerIds { get; set; } = new();
}

public class CustomerLookupItemDto
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Tier { get; set; } = string.Empty;
    public bool IsActive { get; set; }
}
