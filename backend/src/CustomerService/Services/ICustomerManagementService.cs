using CustomerService.DTOs;
using MiniMart.Shared.Responses;

namespace CustomerService.Services;

/// <summary>
/// Kết quả trả về từ tầng nghiệp vụ kèm HTTP status code phù hợp.
/// </summary>
public sealed record ServiceResult<T>(ApiResponse<T> Body, int StatusCode = 200);

/// <summary>
/// Giao diện nghiệp vụ quản lý khách hàng và điểm tích lũy.
/// </summary>
public interface ICustomerManagementService
{
    Task<PagedResponse<CustomerDto>> GetCustomersAsync(
        string? search,
        string? tier,
        bool? isActive,
        int page,
        int pageSize,
        bool includeInactive,
        CancellationToken ct = default);

    Task<ServiceResult<CustomerDto>> GetCustomerByIdAsync(int id, bool includeInactive = true, CancellationToken ct = default);
    Task<ServiceResult<CustomerDto>> GetByPhoneAsync(string phone, bool includeInactive = true, CancellationToken ct = default);
    Task<ServiceResult<CustomerDto>> GetByUserIdAsync(Guid userId, bool includeInactive = true, CancellationToken ct = default);
    Task<ServiceResult<CustomerDto>> GetOrCreateMeAsync(Guid userId, string? fullNameFromClaim, string? emailFromClaim, CancellationToken ct = default);
    Task<ServiceResult<CustomerDto>> UpdateMeAsync(Guid userId, UpdateCustomerDto dto, CancellationToken ct = default);
    Task<ServiceResult<CustomerDto>> UpdateCustomerAsync(int id, UpdateCustomerDto dto, CancellationToken ct = default);
    Task<ServiceResult<CustomerDto>> UpdateStatusAsync(int id, bool isActive, CancellationToken ct = default);
    Task<ServiceResult<CustomerDto>> CreateCustomerAsync(CreateCustomerDto dto, CancellationToken ct = default);

    Task<ServiceResult<CustomerDto>> AddPointsAsync(int id, AddPointsRequestDto request, bool allowCustomPoints = true, CancellationToken ct = default);
    Task<ServiceResult<RedeemPointsResponseDto>> RedeemPointsAsync(int id, RedeemPointsRequestDto request, CancellationToken ct = default);
    Task<ServiceResult<bool>> RollbackPointsAsync(int id, RollbackPointsRequestDto request, CancellationToken ct = default);

    Task<ServiceResult<PagedResponse<PointHistoryDto>>> GetPointsHistoryAsync(int id, int page, int pageSize, CancellationToken ct = default);
    Task<ServiceResult<PagedResponse<PointHistoryDto>>> GetMyPointsHistoryAsync(Guid userId, int page, int pageSize, CancellationToken ct = default);
    Task<ServiceResult<PagedResponse<CustomerOrderDto>>> GetCustomerOrdersAsync(int id, bool includeInactive, int page, int pageSize, CancellationToken ct = default);
    Task<ServiceResult<PagedResponse<CustomerOrderDto>>> GetMyOrdersAsync(Guid userId, int page, int pageSize, CancellationToken ct = default);
    Task<ServiceResult<CustomerTierStatsDto>> GetTierStatsAsync(CancellationToken ct = default);
    Task<ServiceResult<List<CustomerLookupItemDto>>> LookupCustomersAsync(List<int> customerIds, CancellationToken ct = default);
}
