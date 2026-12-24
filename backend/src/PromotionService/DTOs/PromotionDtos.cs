using System.ComponentModel.DataAnnotations;

namespace PromotionService.DTOs;

public class SavePromotionRequestDto
{
    [Required, StringLength(50)] public string Code { get; set; } = string.Empty;
    [Required, StringLength(150)] public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    [Required] public string DiscountType { get; set; } = "Percentage";
    [Range(typeof(decimal), "0.01", "1000000000")] public decimal DiscountValue { get; set; }
    [Range(typeof(decimal), "0", "1000000000")] public decimal? MaxDiscountAmount { get; set; }
    [Range(typeof(decimal), "0", "1000000000")] public decimal MinOrderAmount { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    [Range(1, int.MaxValue)] public int UsageLimit { get; set; }
    public bool IsActive { get; set; } = true;
    public bool AllowCashierSend { get; set; } = true;
}

public class PromotionDto
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string DiscountType { get; set; } = string.Empty;
    public decimal DiscountValue { get; set; }
    public decimal? MaxDiscountAmount { get; set; }
    public decimal MinOrderAmount { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public int UsageLimit { get; set; }
    public int UsedCount { get; set; }
    public bool IsActive { get; set; }
    public bool AllowCashierSend { get; set; }
}

public class CalculatePromotionRequestDto
{
    [Required]
    public string PromoCode { get; set; } = string.Empty;

    [Range(0, double.MaxValue)]
    public decimal OrderTotal { get; set; }

    public string? CustomerId { get; set; }
}

public class CalculatePromotionResultDto
{
    public bool IsValid { get; set; }
    public int? PromotionId { get; set; }
    public string PromoCode { get; set; } = string.Empty;
    public decimal DiscountAmount { get; set; }
    public decimal FinalTotal { get; set; }
    public string Message { get; set; } = string.Empty;
}

public class RecordUsageRequestDto
{
    [Required]
    public string PromoCode { get; set; } = string.Empty;

    [Required]
    public string OrderId { get; set; } = string.Empty;

    public string? CustomerId { get; set; }

    [Range(0, double.MaxValue)]
    public decimal DiscountAmount { get; set; }
}

public class RollbackUsageRequestDto
{
    [Required]
    public string PromoCode { get; set; } = string.Empty;

    [Required]
    public string OrderId { get; set; } = string.Empty;
}

public class PromotionUsageStatDto
{
    public int PromotionId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int UsageCount { get; set; }
    public int RefundedCount { get; set; }
    public decimal TotalDiscount { get; set; }
    public int OrderCount { get; set; }
}
