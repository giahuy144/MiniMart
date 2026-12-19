using CustomerService.DTOs;
using MiniMart.Shared.Responses;

namespace CustomerService.Services;

/// <summary>
/// Giao diện gọi OrderService lấy lịch sử mua hàng của khách hàng.
/// </summary>
public interface IOrderHistoryClient
{
    Task<ServiceResult<PagedResponse<CustomerOrderDto>>> GetCustomerOrdersAsync(
        int customerId,
        int page,
        int pageSize,
        CancellationToken ct = default);
}
