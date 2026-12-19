namespace CustomerService.Options;

/// <summary>
/// Cấu hình quy tắc tích điểm và đổi điểm khách hàng thân thiết.
/// </summary>
public class LoyaltySettings
{
    public const string SectionName = "Loyalty";

    /// <summary>
    /// Số tiền chi tiêu (VND) để tích được 1 điểm. Mặc định: 10,000 VND.
    /// </summary>
    public decimal EarnVndPerPoint { get; set; } = 10000m;

    /// <summary>
    /// Giá trị quy đổi (VND) cho 1 điểm khi giảm giá đơn hàng. Mặc định: 1,000 VND.
    /// </summary>
    public decimal RedeemVndPerPoint { get; set; } = 1000m;

    /// <summary>
    /// Số điểm tối thiểu cho mỗi lần đổi điểm. Mặc định: 10 điểm.
    /// </summary>
    public int MinRedeemPoints { get; set; } = 10;
}
