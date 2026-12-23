using System.ComponentModel.DataAnnotations;

namespace CustomerService.DTOs;

/// <summary>A notification in the customer's inbox.</summary>
public sealed record CustomerNotificationDto(
    int Id,
    int BatchId,
    int ProductId,
    string BatchCode,
    DateTimeOffset ExpiryDate,
    decimal DiscountPercent,
    string Title,
    string Message,
    bool IsRead,
    DateTimeOffset CreatedAt);

/// <summary>Urgent near-expiry stock-batch offer to distribute to active customers.</summary>
public sealed record ExpiryOfferRequestDto
{
    [Range(1, int.MaxValue)]
    public int BatchId { get; init; }

    [Range(1, int.MaxValue)]
    public int ProductId { get; init; }

    [Required, StringLength(80, MinimumLength = 1)]
    public string BatchCode { get; init; } = string.Empty;

    [Required]
    public DateTimeOffset? ExpiryDate { get; init; }

    [Range(typeof(decimal), "0.01", "100")]
    public decimal DiscountPercent { get; init; }

    [StringLength(200)]
    public string? Title { get; init; }

    [StringLength(1000)]
    public string? Message { get; init; }
}

/// <summary>Summary of notifications created for an expiry offer.</summary>
public sealed record ExpiryOfferResultDto(int EligibleCustomerCount, int CreatedNotificationCount);
