using System.Net.Http.Json;
using CustomerService.DTOs;
using MiniMart.Shared.Responses;

namespace CustomerService.Services;

/// <summary>
/// Client gọi OrderService qua IHttpClientFactory (timeout 5s + Polly retry).
/// </summary>
public class OrderHistoryClient : IOrderHistoryClient
{
    public const string ClientName = "OrderService";
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<OrderHistoryClient> _logger;

    public OrderHistoryClient(IHttpClientFactory httpClientFactory, ILogger<OrderHistoryClient> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task<ServiceResult<PagedResponse<CustomerOrderDto>>> GetCustomerOrdersAsync(
        int customerId,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var client = _httpClientFactory.CreateClient(ClientName);

        try
        {
            var url = $"api/orders?customerId={customerId}&page={page}&pageSize={pageSize}";
            using var response = await client.GetAsync(url, ct);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("OrderService trả về mã lỗi {StatusCode} khi lấy đơn hàng của CustomerId={CustomerId}.",
                    (int)response.StatusCode, customerId);
                return new ServiceResult<PagedResponse<CustomerOrderDto>>(
                    ApiResponse<PagedResponse<CustomerOrderDto>>.Fail("Dịch vụ đơn hàng tạm thời không phản hồi hợp lệ."), 503);
            }

            var paged = await response.Content.ReadFromJsonAsync<PagedResponse<CustomerOrderDto>>(cancellationToken: ct);
            if (paged == null)
            {
                return new ServiceResult<PagedResponse<CustomerOrderDto>>(
                    ApiResponse<PagedResponse<CustomerOrderDto>>.Fail("Không thể đọc dữ liệu từ dịch vụ đơn hàng."), 503);
            }

            return new ServiceResult<PagedResponse<CustomerOrderDto>>(
                ApiResponse<PagedResponse<CustomerOrderDto>>.Ok(paged));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            _logger.LogError(ex, "Lỗi kết nối hoặc timeout khi gọi OrderService cho CustomerId={CustomerId}.", customerId);
            return new ServiceResult<PagedResponse<CustomerOrderDto>>(
                ApiResponse<PagedResponse<CustomerOrderDto>>.Fail("Dịch vụ đơn hàng tạm thời không khả dụng. Vui lòng thử lại sau."), 503);
        }
    }
}
