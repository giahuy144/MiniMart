using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using MiniMart.Shared.Responses;
using MiniMart.Shared.Security;
using OrderService.Data;
using OrderService.DTOs;
using OrderService.Models;

namespace OrderService.Services;

public interface IOrderOrchestrationService
{
    Task<ApiResponse<OrderDto>> ProcessOrderCheckoutAsync(CreateOrderRequestDto request, string username);
    Task<ApiResponse<bool>> CancelOrderAsync(Guid orderId, string reason);
}

public class OrderOrchestrationService : IOrderOrchestrationService
{
    private readonly OrderDbContext _context;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _config;
    private readonly ILogger<OrderOrchestrationService> _logger;

    public OrderOrchestrationService(
        OrderDbContext context,
        IHttpClientFactory httpClientFactory,
        IConfiguration config,
        ILogger<OrderOrchestrationService> logger)
    {
        _context = context;
        _httpClientFactory = httpClientFactory;
        _config = config;
        _logger = logger;
    }

    private string ProductServiceUrl => _config["Services:ProductServiceUrl"] ?? "http://localhost:5002";
    private string InventoryServiceUrl => _config["Services:InventoryServiceUrl"] ?? "http://localhost:5003";
    private string PromotionServiceUrl => _config["Services:PromotionServiceUrl"] ?? "http://localhost:5004";
    private string CustomerServiceUrl => _config["Services:CustomerServiceUrl"] ?? "http://localhost:5006";

    public async Task<ApiResponse<OrderDto>> ProcessOrderCheckoutAsync(CreateOrderRequestDto request, string username)
    {
        var client = _httpClientFactory.CreateClient();
        var customerClient = CreateInternalClient();
        var orderNumber = $"ORD-{DateTime.UtcNow:yyyyMMddHHmmss}";

        // BƯỚC 0: Xác minh CustomerId tồn tại và đang hoạt động (trước khi trừ kho/khuyến mãi)
        if (request.CustomerId.HasValue && request.CustomerId.Value > 0)
        {
            try
            {
                using var custRes = await customerClient.GetAsync($"{CustomerServiceUrl}/api/customers/{request.CustomerId.Value}");
                if (!custRes.IsSuccessStatusCode)
                {
                    return ApiResponse<OrderDto>.Fail($"Không tìm thấy thông tin khách hàng #{request.CustomerId.Value}.");
                }

                var custData = await custRes.Content.ReadFromJsonAsync<ApiResponse<CustomerTempDto>>();
                if (custData == null || !custData.Success || custData.Data == null)
                {
                    return ApiResponse<OrderDto>.Fail($"Không tìm thấy thông tin khách hàng #{request.CustomerId.Value}.");
                }

                if (!custData.Data.IsActive)
                {
                    return ApiResponse<OrderDto>.Fail("Tài khoản khách hàng đã bị vô hiệu hóa, không thể tạo đơn hàng.");
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi kết nối CustomerService khi xác minh CustomerId={CustomerId}", request.CustomerId.Value);
                return ApiResponse<OrderDto>.Fail("Không thể kết nối đến Customer Service để xác minh khách hàng.");
            }
        }
        else if (request.RedeemPoints.HasValue && request.RedeemPoints.Value > 0)
        {
            return ApiResponse<OrderDto>.Fail("Cần có thông tin khách hàng hợp lệ để đổi điểm tích lũy.");
        }

        var order = new Order
        {
            Id = Guid.NewGuid(),
            OrderNumber = orderNumber,
            CustomerId = request.CustomerId,
            CustomerName = request.CustomerName ?? "Khách vãng lai",
            CustomerPhone = request.CustomerPhone ?? string.Empty,
            CreatedBy = username,
            Status = "Pending",
            PaymentStatus = "Unpaid",
            PromotionCode = request.PromotionCode?.Trim() ?? string.Empty,
            Notes = request.Notes,
            CreatedAt = DateTime.UtcNow
        };

        // BƯỚC 1: Gọi Product Service để lấy thông tin snapshot và giá bán
        decimal subTotal = 0;
        foreach (var item in request.Items)
        {
            try
            {
                var prodRes = await client.GetFromJsonAsync<ApiResponse<ProductTempDto>>($"{ProductServiceUrl}/api/products/{item.ProductId}");
                if (prodRes == null || !prodRes.Success || prodRes.Data == null)
                {
                    return ApiResponse<OrderDto>.Fail($"Không thể tìm thấy thông tin sản phẩm #{item.ProductId} từ Product Service.");
                }

                if (prodRes.Data.Status != "Active")
                {
                    return ApiResponse<OrderDto>.Fail($"Sản phẩm '{prodRes.Data.Name}' đã ngừng kinh doanh.");
                }

                var detail = new OrderDetail
                {
                    OrderId = order.Id,
                    ProductId = prodRes.Data.Id,
                    Barcode = prodRes.Data.Barcode,
                    ProductName = prodRes.Data.Name,
                    UnitPrice = prodRes.Data.SellingPrice,
                    Quantity = item.Quantity
                };

                subTotal += detail.TotalPrice;
                order.Details.Add(detail);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi gọi ProductService");
                return ApiResponse<OrderDto>.Fail("Không thể kết nối đến Product Service để xác thực sản phẩm.");
            }
        }

        order.SubTotal = subTotal;
        decimal promoDiscount = 0;

        // BƯỚC 2: Gọi Promotion Service để tính giảm giá (nếu có mã)
        if (!string.IsNullOrWhiteSpace(order.PromotionCode))
        {
            try
            {
                var promoReq = new
                {
                    PromoCode = order.PromotionCode,
                    OrderTotal = subTotal,
                    CustomerId = request.CustomerId?.ToString()
                };

                var promoRes = await client.PostAsJsonAsync($"{PromotionServiceUrl}/api/promotions/calculate", promoReq);
                if (promoRes.IsSuccessStatusCode)
                {
                    var promoData = await promoRes.Content.ReadFromJsonAsync<ApiResponse<PromoCalculateResultTempDto>>();
                    if (promoData != null && promoData.Success && promoData.Data != null && promoData.Data.IsValid)
                    {
                        promoDiscount = promoData.Data.DiscountAmount;
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Không thể kết nối Promotion Service, tiếp tục với 0 giảm giá");
            }
        }

        // BƯỚC 2b: Đổi điểm tích lũy (nếu có RedeemPoints)
        decimal pointDiscount = 0;
        bool pointsRedeemed = false;
        if (request.RedeemPoints.HasValue && request.RedeemPoints.Value > 0 && request.CustomerId.HasValue)
        {
            var amountAfterPromo = Math.Max(0, subTotal - promoDiscount);
            try
            {
                using var redeemRes = await customerClient.PostAsJsonAsync(
                    $"{CustomerServiceUrl}/api/customers/{request.CustomerId.Value}/points/redeem",
                    new
                    {
                        OrderId = order.OrderNumber,
                        Points = request.RedeemPoints.Value,
                        OrderTotal = amountAfterPromo
                    });

                var redeemData = await redeemRes.Content.ReadFromJsonAsync<ApiResponse<RedeemPointsTempDto>>();
                if (!redeemRes.IsSuccessStatusCode || redeemData == null || !redeemData.Success || redeemData.Data == null)
                {
                    return ApiResponse<OrderDto>.Fail(redeemData?.Message ?? "Không thể đổi điểm tích lũy cho đơn hàng.");
                }

                pointDiscount = redeemData.Data.DiscountAmount;
                pointsRedeemed = true;
                order.Notes += $" | Đổi {request.RedeemPoints.Value} điểm (-{pointDiscount:N0}đ)";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi kết nối CustomerService khi đổi điểm cho OrderNumber={OrderNumber}", order.OrderNumber);
                return ApiResponse<OrderDto>.Fail("Không thể kết nối đến Customer Service để đổi điểm.");
            }
        }

        order.DiscountAmount = promoDiscount + pointDiscount;
        order.TotalAmount = Math.Max(0, subTotal - order.DiscountAmount);

        // BƯỚC 3: Gọi Inventory Service để kiểm tra và trừ kho
        var deductReq = new
        {
            OrderId = order.OrderNumber,
            Items = order.Details.Select(d => new { d.ProductId, d.Quantity }).ToList(),
            PerformedBy = username
        };

        bool inventoryDeducted = false;
        try
        {
            var invRes = await client.PostAsJsonAsync($"{InventoryServiceUrl}/api/inventory/deduct", deductReq);
            if (!invRes.IsSuccessStatusCode)
            {
                var invError = await invRes.Content.ReadFromJsonAsync<ApiResponse<bool>>();
                if (pointsRedeemed && request.CustomerId.HasValue)
                {
                    await RollbackCustomerPointsSafeAsync(customerClient, request.CustomerId.Value, order.OrderNumber, "Không đủ hàng trong kho");
                }

                order.Status = "Failed";
                _context.Orders.Add(order);
                await _context.SaveChangesAsync();
                return ApiResponse<OrderDto>.Fail(invError?.Message ?? "Không đủ hàng trong kho để tạo đơn.");
            }
            inventoryDeducted = true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi kết nối Inventory Service khi trừ kho");
            if (pointsRedeemed && request.CustomerId.HasValue)
            {
                await RollbackCustomerPointsSafeAsync(customerClient, request.CustomerId.Value, order.OrderNumber, "Lỗi kết nối kho");
            }

            order.Status = "Failed";
            _context.Orders.Add(order);
            await _context.SaveChangesAsync();
            return ApiResponse<OrderDto>.Fail("Lỗi kết nối đến Inventory Service khi kiểm tra tồn kho.");
        }

        // BƯỚC 4: Hoàn tất đơn hàng và ghi nhận thanh toán
        try
        {
            order.Status = "Confirmed";
            order.PaymentStatus = "Paid";

            order.Payments.Add(new Payment
            {
                OrderId = order.Id,
                PaymentMethod = request.PaymentMethod,
                Amount = order.TotalAmount,
                TransactionReference = $"TXN-{DateTime.UtcNow:yyyyMMddHHmmss}",
                Status = "Success",
                PaymentTime = DateTime.UtcNow
            });

            _context.Orders.Add(order);
            await _context.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi xảy ra trong quá trình hoàn tất đơn hàng, tiến hành Rollback Kho & Điểm");

            if (pointsRedeemed && request.CustomerId.HasValue)
            {
                await RollbackCustomerPointsSafeAsync(customerClient, request.CustomerId.Value, order.OrderNumber, "Lỗi hệ thống khi lưu hóa đơn");
            }

            // BƯỚC 5: ROLLBACK kho nếu có lỗi sau khi trừ kho
            if (inventoryDeducted)
            {
                var rollbackReq = new
                {
                    OrderId = order.OrderNumber,
                    Items = order.Details.Select(d => new { d.ProductId, d.Quantity }).ToList(),
                    Reason = "Lỗi hệ thống khi lưu hóa đơn"
                };
                try
                {
                    await client.PostAsJsonAsync($"{InventoryServiceUrl}/api/inventory/rollback", rollbackReq);
                }
                catch (Exception rbEx)
                {
                    _logger.LogError(rbEx, "Lỗi hoàn kho cho đơn hàng {OrderNumber}", order.OrderNumber);
                }
            }

            order.Status = "Failed";
            await _context.SaveChangesAsync();
            return ApiResponse<OrderDto>.Fail("Đã xảy ra lỗi trong quá trình xử lý đơn hàng. Tồn kho đã được hoàn tác an toàn.");
        }

        // Ghi nhận lượt sử dụng khuyến mãi (nếu có áp dụng)
        if (!string.IsNullOrWhiteSpace(order.PromotionCode) && promoDiscount > 0)
        {
            _ = client.PostAsJsonAsync($"{PromotionServiceUrl}/api/promotions/record-usage", new
            {
                PromoCode = order.PromotionCode,
                OrderId = order.OrderNumber,
                CustomerId = request.CustomerId?.ToString(),
                DiscountAmount = promoDiscount
            });
        }

        // Gọi Customer Service cộng điểm tích lũy (await, lỗi sau khi Confirmed không làm hỏng đơn nhưng phải log Error đối soát)
        if (request.CustomerId.HasValue && request.CustomerId.Value > 0)
        {
            try
            {
                using var earnRes = await customerClient.PostAsJsonAsync(
                    $"{CustomerServiceUrl}/api/customers/{request.CustomerId.Value}/points/add",
                    new
                    {
                        OrderId = order.OrderNumber,
                        OrderTotal = order.TotalAmount
                    });

                if (!earnRes.IsSuccessStatusCode)
                {
                    _logger.LogError(
                        "Không thể cộng điểm cho đơn hàng đã xác nhận OrderNumber={OrderNumber}, CustomerId={CustomerId}, StatusCode={StatusCode}. Cần đối soát thủ công.",
                        order.OrderNumber, request.CustomerId.Value, (int)earnRes.StatusCode);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Lỗi ngoại lệ khi cộng điểm cho đơn hàng đã xác nhận OrderNumber={OrderNumber}, CustomerId={CustomerId}. Cần đối soát thủ công.",
                    order.OrderNumber, request.CustomerId.Value);
            }
        }

        var resultDto = MapToDto(order);
        return ApiResponse<OrderDto>.Ok(resultDto, "Tạo đơn hàng và thanh toán thành công!");
    }

    public async Task<ApiResponse<bool>> CancelOrderAsync(Guid orderId, string reason)
    {
        var order = await _context.Orders.Include(o => o.Details).FirstOrDefaultAsync(o => o.Id == orderId);
        if (order == null)
        {
            return ApiResponse<bool>.Fail("Không tìm thấy đơn hàng.");
        }

        if (order.Status == "Cancelled")
        {
            return ApiResponse<bool>.Fail("Đơn hàng này đã được hủy trước đó.");
        }

        var client = _httpClientFactory.CreateClient();
        var customerClient = CreateInternalClient();

        // 1. Hoàn lại kho
        var rollbackReq = new
        {
            OrderId = order.OrderNumber,
            Items = order.Details.Select(d => new { d.ProductId, d.Quantity }).ToList(),
            Reason = reason
        };
        _ = client.PostAsJsonAsync($"{InventoryServiceUrl}/api/inventory/rollback", rollbackReq);

        // 2. Hoàn lại lượt khuyến mãi
        if (!string.IsNullOrWhiteSpace(order.PromotionCode))
        {
            _ = client.PostAsJsonAsync($"{PromotionServiceUrl}/api/promotions/rollback-usage", new
            {
                PromoCode = order.PromotionCode,
                OrderId = order.OrderNumber
            });
        }

        // 3. Hoàn lại điểm tích lũy & điểm đã đổi (await + log đối soát nếu lỗi)
        if (order.CustomerId.HasValue)
        {
            await RollbackCustomerPointsSafeAsync(customerClient, order.CustomerId.Value, order.OrderNumber, reason, order.TotalAmount);
        }

        order.Status = "Cancelled";
        order.Notes += $" | Đã hủy đơn: {reason}";
        await _context.SaveChangesAsync();

        return ApiResponse<bool>.Ok(true, "Hủy đơn hàng và hoàn trả tài nguyên thành công.");
    }

    private async Task RollbackCustomerPointsSafeAsync(
        HttpClient customerClient,
        int customerId,
        string orderNumber,
        string reason,
        decimal? orderTotal = null)
    {
        try
        {
            using var res = await customerClient.PostAsJsonAsync(
                $"{CustomerServiceUrl}/api/customers/{customerId}/points/rollback",
                new
                {
                    OrderId = orderNumber,
                    Reason = reason,
                    OrderTotal = orderTotal
                });

            if (!res.IsSuccessStatusCode)
            {
                _logger.LogError(
                    "Lỗi hoàn điểm cho OrderNumber={OrderNumber}, CustomerId={CustomerId}, StatusCode={StatusCode}. Cần đối soát thủ công.",
                    orderNumber, customerId, (int)res.StatusCode);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Lỗi ngoại lệ khi hoàn điểm cho OrderNumber={OrderNumber}, CustomerId={CustomerId}. Cần đối soát thủ công.",
                orderNumber, customerId);
        }
    }

    private HttpClient CreateInternalClient()
    {
        var client = _httpClientFactory.CreateClient();
        var internalKey = _config["InternalApi:Key"];
        if (!string.IsNullOrWhiteSpace(internalKey))
        {
            client.DefaultRequestHeaders.Remove(InternalOrRolesAttribute.HeaderName);
            client.DefaultRequestHeaders.Add(InternalOrRolesAttribute.HeaderName, internalKey);
        }
        return client;
    }

    private static OrderDto MapToDto(Order o) => new()
    {
        Id = o.Id,
        OrderNumber = o.OrderNumber,
        CustomerId = o.CustomerId,
        CustomerName = o.CustomerName,
        CustomerPhone = o.CustomerPhone,
        CreatedBy = o.CreatedBy,
        SubTotal = o.SubTotal,
        DiscountAmount = o.DiscountAmount,
        TotalAmount = o.TotalAmount,
        PromotionCode = o.PromotionCode,
        Status = o.Status,
        PaymentStatus = o.PaymentStatus,
        Notes = o.Notes,
        CreatedAt = o.CreatedAt,
        Details = o.Details.Select(d => new OrderDetailDto
        {
            Id = d.Id,
            ProductId = d.ProductId,
            Barcode = d.Barcode,
            ProductName = d.ProductName,
            UnitPrice = d.UnitPrice,
            Quantity = d.Quantity,
            TotalPrice = d.TotalPrice
        }).ToList(),
        Payments = o.Payments.Select(p => new PaymentDto
        {
            Id = p.Id,
            PaymentMethod = p.PaymentMethod,
            Amount = p.Amount,
            TransactionReference = p.TransactionReference,
            Status = p.Status,
            PaymentTime = p.PaymentTime
        }).ToList()
    };
}

// Temporary DTOs for deserializing responses from other services
public class ProductTempDto
{
    public int Id { get; set; }
    public string Barcode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public decimal SellingPrice { get; set; }
    public string Status { get; set; } = string.Empty;
}

public class PromoCalculateResultTempDto
{
    public bool IsValid { get; set; }
    public decimal DiscountAmount { get; set; }
}

public class CustomerTempDto
{
    public int Id { get; set; }
    public bool IsActive { get; set; }
}

public class RedeemPointsTempDto
{
    public decimal DiscountAmount { get; set; }
}
