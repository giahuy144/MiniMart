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
    Task<ApiResponse<OrderDto>> ProcessOrderCheckoutAsync(CreateOrderRequestDto request, string username, CancellationToken cancellationToken = default);
    Task<ApiResponse<QrPaymentInfoDto>> GetOrderQrPaymentAsync(Guid orderId, int? customerScopeId, bool isCustomerOnly, CancellationToken cancellationToken = default);
    Task<ApiResponse<OrderDto>> ConfirmPaymentAsync(Guid orderId, ConfirmPaymentRequestDto? request, string username, CancellationToken cancellationToken = default);
    Task<ApiResponse<bool>> CancelOrderAsync(Guid orderId, string reason, CancellationToken cancellationToken = default);
}

public class OrderOrchestrationService : IOrderOrchestrationService
{
    private const string HttpClientName = "MiniMartServices";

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

    public async Task<ApiResponse<OrderDto>> ProcessOrderCheckoutAsync(
        CreateOrderRequestDto request,
        string username,
        CancellationToken cancellationToken = default)
    {
        if (request.Items is null || request.Items.Count == 0)
        {
            return ApiResponse<OrderDto>.Fail("Đơn hàng phải có ít nhất 1 sản phẩm.");
        }
        if (request.Items.Any(i => i.Quantity <= 0 || i.Quantity > 1000))
        {
            return ApiResponse<OrderDto>.Fail("Số lượng mỗi sản phẩm phải từ 1 đến 1.000.");
        }

        var normalizedPaymentMethod = NormalizePaymentMethod(request.PaymentMethod);
        if (normalizedPaymentMethod is null)
        {
            return ApiResponse<OrderDto>.Fail("Phương thức thanh toán không hợp lệ (chỉ hỗ trợ Cash, Banking, Card).");
        }

        var cardLast4 = request.CardInfo?.CardLast4?.Trim();
        if (!string.IsNullOrEmpty(cardLast4) && (cardLast4.Length != 4 || !cardLast4.All(char.IsAsciiDigit)))
        {
            return ApiResponse<OrderDto>.Fail("4 số cuối thẻ phải gồm đúng 4 chữ số.");
        }

        var client = _httpClientFactory.CreateClient(HttpClientName);
        var customerClient = CreateInternalClient();
        var utcNow = DateTime.UtcNow;
        var orderNumber = $"ORD-{utcNow:yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";

        // BƯỚC 0: Xác minh CustomerId tồn tại và đang hoạt động
        if (request.CustomerId is > 0)
        {
            try
            {
                using var custRes = await customerClient.GetAsync(
                    $"{CustomerServiceUrl}/api/customers/{request.CustomerId.Value}",
                    cancellationToken);

                if (!custRes.IsSuccessStatusCode)
                {
                    return ApiResponse<OrderDto>.Fail($"Không tìm thấy thông tin khách hàng #{request.CustomerId.Value}.");
                }

                var custData = await custRes.Content.ReadFromJsonAsync<ApiResponse<CustomerTempDto>>(cancellationToken);
                if (custData is null || !custData.Success || custData.Data is null)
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
        else if (request.RedeemPoints is > 0)
        {
            return ApiResponse<OrderDto>.Fail("Cần có thông tin khách hàng hợp lệ để đổi điểm tích lũy.");
        }

        var order = new Order
        {
            Id = Guid.NewGuid(),
            OrderNumber = orderNumber,
            CustomerId = request.CustomerId,
            CustomerName = string.IsNullOrWhiteSpace(request.CustomerName) ? "Khách vãng lai" : request.CustomerName.Trim(),
            CustomerPhone = request.CustomerPhone?.Trim() ?? string.Empty,
            CreatedBy = string.IsNullOrWhiteSpace(username) ? "Thu Ngân" : username,
            Status = "Pending",
            PaymentStatus = "Unpaid",
            PromotionCode = request.PromotionCode?.Trim() ?? string.Empty,
            Notes = request.Notes ?? string.Empty,
            CreatedAt = utcNow
        };

        // BƯỚC 1: Lấy snapshot sản phẩm & giá bán
        decimal subTotal = 0;
        foreach (var item in request.Items)
        {
            try
            {
                var prodRes = await client.GetFromJsonAsync<ApiResponse<ProductTempDto>>(
                    $"{ProductServiceUrl}/api/products/{item.ProductId}",
                    cancellationToken);

                if (prodRes is null || !prodRes.Success || prodRes.Data is null)
                {
                    return ApiResponse<OrderDto>.Fail($"Không thể tìm thấy thông tin sản phẩm #{item.ProductId} từ Product Service.");
                }

                if (!string.Equals(prodRes.Data.Status, "Active", StringComparison.OrdinalIgnoreCase))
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
                _logger.LogError(ex, "Lỗi khi gọi ProductService cho ProductId={ProductId}", item.ProductId);
                return ApiResponse<OrderDto>.Fail("Không thể kết nối đến Product Service để xác thực sản phẩm.");
            }
        }

        order.SubTotal = subTotal;
        var batchDiscount = 0m;
        bool inventoryDeducted = false;

        // Deduct first so all later discounts are calculated from FEFO allocations.
        var deductReq = new
        {
            OrderId = order.OrderNumber,
            Items = order.Details.Select(d => new { d.ProductId, d.Quantity }).ToList(),
            PerformedBy = order.CreatedBy
        };

        try
        {
            using var invRes = await client.PostAsJsonAsync(
                $"{InventoryServiceUrl}/api/inventory/deduct",
                deductReq,
                cancellationToken);

            if (!invRes.IsSuccessStatusCode)
            {
                var rawBody = await invRes.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogError(
                    "Inventory Service trả về HTTP {StatusCode} khi trừ kho cho đơn {OrderNumber}: {Body}",
                    (int)invRes.StatusCode,
                    order.OrderNumber,
                    rawBody);

                string? parsedMessage = null;
                try
                {
                    var invError = System.Text.Json.JsonSerializer.Deserialize<ApiResponse<object?>>(
                        rawBody,
                        new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                    parsedMessage = invError?.Message;
                }
                catch (System.Text.Json.JsonException)
                {
                }

                var reason = !string.IsNullOrWhiteSpace(parsedMessage)
                    ? parsedMessage
                    : $"Inventory Service lỗi HTTP {(int)invRes.StatusCode} khi kiểm tra tồn kho.";
                await TryPersistFailedOrderAsync(order, reason);
                return ApiResponse<OrderDto>.Fail(reason);
            }

            inventoryDeducted = true;
            var inventoryResult = await invRes.Content.ReadFromJsonAsync<ApiResponse<DeductStockTempDto>>(cancellationToken);
            if (inventoryResult is not { Success: true, Data.Allocations: not null })
            {
                await RollbackInventorySafeAsync(client, order, "Phản hồi FEFO không hợp lệ");
                await TryPersistFailedOrderAsync(order, "Inventory Service trả về phân bổ FEFO không hợp lệ.");
                return ApiResponse<OrderDto>.Fail("Không thể xác nhận giá bán theo lô từ Inventory Service.");
            }

            var requestedQuantities = order.Details
                .GroupBy(detail => detail.ProductId)
                .ToDictionary(group => group.Key, group => group.Sum(detail => detail.Quantity));
            var allocatedQuantities = new Dictionary<int, int>();

            foreach (var allocation in inventoryResult.Data.Allocations)
            {
                if (allocation.Quantity <= 0 ||
                    allocation.AppliedDiscountPercent is not (0 or 20 or 50) ||
                    !requestedQuantities.ContainsKey(allocation.ProductId))
                {
                    await RollbackInventorySafeAsync(client, order, "Phân bổ FEFO không hợp lệ");
                    await TryPersistFailedOrderAsync(order, "Inventory Service trả về phân bổ FEFO không hợp lệ.");
                    return ApiResponse<OrderDto>.Fail("Phân bổ lô hàng không khớp với đơn hàng.");
                }

                allocatedQuantities[allocation.ProductId] =
                    allocatedQuantities.GetValueOrDefault(allocation.ProductId) + allocation.Quantity;
                var unitPrice = order.Details.First(detail => detail.ProductId == allocation.ProductId).UnitPrice;
                batchDiscount += Math.Round(
                    unitPrice * allocation.Quantity * allocation.AppliedDiscountPercent / 100m,
                    2,
                    MidpointRounding.AwayFromZero);
            }

            if (requestedQuantities.Any(pair => allocatedQuantities.GetValueOrDefault(pair.Key) != pair.Value))
            {
                await RollbackInventorySafeAsync(client, order, "Số lượng phân bổ FEFO không khớp");
                await TryPersistFailedOrderAsync(order, "Số lượng phân bổ FEFO không khớp với đơn hàng.");
                return ApiResponse<OrderDto>.Fail("Số lượng hàng được phân bổ theo lô không khớp với đơn.");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi kết nối Inventory Service khi trừ kho cho đơn {OrderNumber}: {ErrorMessage}", order.OrderNumber, ex.Message);
            if (inventoryDeducted)
                await RollbackInventorySafeAsync(client, order, "Phản hồi phân bổ FEFO không hợp lệ");
            await TryPersistFailedOrderAsync(order, $"Lỗi kết nối Inventory Service khi trừ kho: {ex.Message}");
            return ApiResponse<OrderDto>.Fail($"Lỗi kết nối đến Inventory Service khi kiểm tra tồn kho: {ex.Message}");
        }

        if (batchDiscount > 0)
        {
            order.Notes = string.IsNullOrWhiteSpace(order.Notes)
                ? $"Giảm giá cận date theo lô (-{batchDiscount:N0}đ)"
                : $"{order.Notes} | Giảm giá cận date theo lô (-{batchDiscount:N0}đ)";
        }

        var amountAfterBatchDiscount = Math.Max(0, subTotal - batchDiscount);

        // BƯỚC 2: Khuyến mãi
        decimal promoDiscount = 0;
        var manuallyRequestedPromoCode = order.PromotionCode;
        try
        {
            if (!string.IsNullOrWhiteSpace(manuallyRequestedPromoCode))
            {
                var manualPromo = await CalculatePromotionAsync(
                    client,
                    manuallyRequestedPromoCode,
                    amountAfterBatchDiscount,
                    request.CustomerId?.ToString(),
                    cancellationToken);
                if (!manualPromo.IsValid)
                {
                    await RollbackInventorySafeAsync(client, order, "Mã khuyến mãi không hợp lệ");
                    await TryPersistFailedOrderAsync(order, manualPromo.Message);
                    return ApiResponse<OrderDto>.Fail(manualPromo.Message);
                }
                promoDiscount = Math.Clamp(manualPromo.DiscountAmount, 0, amountAfterBatchDiscount);
            }
            else
            {
                var bestPromo = await CalculateBestPromotionAsync(
                    client,
                    amountAfterBatchDiscount,
                    request.CustomerId?.ToString(),
                    cancellationToken);
                if (bestPromo is not null)
                {
                    order.PromotionCode = bestPromo.Value.PromoCode;
                    promoDiscount = Math.Clamp(bestPromo.Value.DiscountAmount, 0, amountAfterBatchDiscount);
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await RollbackInventorySafeAsync(client, order, "Checkout bị hủy trước khi áp dụng khuyến mãi");
            await TryPersistFailedOrderAsync(order, "Checkout bị hủy trước khi hoàn tất.");
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Không thể xác định khuyến mãi cho đơn {OrderNumber}", order.OrderNumber);
            await RollbackInventorySafeAsync(client, order, "Không thể xác định khuyến mãi");
            await TryPersistFailedOrderAsync(order, "Không thể kết nối Promotion Service để áp dụng khuyến mãi.");
            return ApiResponse<OrderDto>.Fail("Không thể kiểm tra khuyến mãi. Vui lòng thử lại.");
        }

        if (promoDiscount > 0)
        {
            var appliedPromoNote = string.IsNullOrWhiteSpace(manuallyRequestedPromoCode)
                ? $"Tự động áp dụng mã {order.PromotionCode} (-{promoDiscount:N0}đ)"
                : $"Áp dụng mã {order.PromotionCode} (-{promoDiscount:N0}đ)";
            order.Notes = string.IsNullOrWhiteSpace(order.Notes)
                ? appliedPromoNote
                : $"{order.Notes} | {appliedPromoNote}";
        }

        // BƯỚC 2b: Đổi điểm tích lũy
        decimal pointDiscount = 0;
        bool pointsRedeemed = false;
        if (request.RedeemPoints is > 0 && request.CustomerId is > 0)
        {
            var amountAfterPromo = Math.Max(0, amountAfterBatchDiscount - promoDiscount);
            try
            {
                using var redeemRes = await customerClient.PostAsJsonAsync(
                    $"{CustomerServiceUrl}/api/customers/{request.CustomerId.Value}/points/redeem",
                    new
                    {
                        OrderId = order.OrderNumber,
                        Points = request.RedeemPoints.Value,
                        OrderTotal = amountAfterPromo
                    },
                    cancellationToken);

                var redeemData = await redeemRes.Content.ReadFromJsonAsync<ApiResponse<RedeemPointsTempDto>>(cancellationToken);
                if (!redeemRes.IsSuccessStatusCode || redeemData is null || !redeemData.Success || redeemData.Data is null)
                {
                    await RollbackInventorySafeAsync(client, order, "Không thể đổi điểm tích lũy");
                    await TryPersistFailedOrderAsync(order, redeemData?.Message ?? "Không thể đổi điểm tích lũy cho đơn hàng.");
                    return ApiResponse<OrderDto>.Fail(redeemData?.Message ?? "Không thể đổi điểm tích lũy cho đơn hàng.");
                }

                pointDiscount = Math.Clamp(redeemData.Data.DiscountAmount, 0, amountAfterPromo);
                pointsRedeemed = true;
                order.Notes = string.IsNullOrWhiteSpace(order.Notes)
                    ? $"Đổi {request.RedeemPoints.Value} điểm (-{pointDiscount:N0}đ)"
                    : $"{order.Notes} | Đổi {request.RedeemPoints.Value} điểm (-{pointDiscount:N0}đ)";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi kết nối CustomerService khi đổi điểm cho OrderNumber={OrderNumber}", order.OrderNumber);
                await RollbackInventorySafeAsync(client, order, "Lỗi kết nối khi đổi điểm");
                await TryPersistFailedOrderAsync(order, "Không thể kết nối Customer Service để đổi điểm.");
                return ApiResponse<OrderDto>.Fail("Không thể kết nối đến Customer Service để đổi điểm.");
            }
        }

        order.DiscountAmount = batchDiscount + promoDiscount + pointDiscount;
        order.TotalAmount = Math.Max(0, subTotal - order.DiscountAmount);

        // BƯỚC 4: Hoàn tất / giữ chờ xác nhận thanh toán
        var isBankingPending = string.Equals(normalizedPaymentMethod, "Banking", StringComparison.OrdinalIgnoreCase);
        var txnRef = !string.IsNullOrWhiteSpace(request.TransactionReference)
            ? request.TransactionReference.Trim()
            : !string.IsNullOrWhiteSpace(request.CardInfo?.AuthCode)
                ? request.CardInfo.AuthCode.Trim()
                : $"TXN-{DateTime.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..4].ToUpperInvariant()}";

        try
        {
            order.Status = isBankingPending ? "Pending" : "Confirmed";
            order.PaymentStatus = isBankingPending ? "Unpaid" : "Paid";

            order.Payments.Add(new Payment
            {
                OrderId = order.Id,
                PaymentMethod = normalizedPaymentMethod,
                Amount = order.TotalAmount,
                TransactionReference = txnRef,
                CardLast4 = normalizedPaymentMethod == "Card" ? cardLast4 : null,
                CardBrand = normalizedPaymentMethod == "Card" ? request.CardInfo?.CardBrand?.Trim() : null,
                ProviderCode = normalizedPaymentMethod switch
                {
                    "Banking" => "VIETQR",
                    "Card" => "POS_CARD",
                    _ => "CASH_DRAWER"
                },
                Status = isBankingPending ? "Pending" : "Success",
                PaymentTime = DateTime.UtcNow,
                ConfirmedAt = isBankingPending ? null : DateTime.UtcNow
            });

            _context.Orders.Add(order);
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi hoàn tất đơn hàng {OrderNumber}, bắt đầu Rollback Kho & Điểm", order.OrderNumber);

            if (pointsRedeemed && request.CustomerId is > 0)
            {
                await RollbackCustomerPointsSafeAsync(customerClient, request.CustomerId.Value, order.OrderNumber, "Lỗi hệ thống khi lưu hóa đơn");
            }

            bool rollbackOk = false;
            if (inventoryDeducted)
            {
                var rollbackReq = new
                {
                    OrderId = order.OrderNumber,
                    Items = order.Details.Select(d => new { d.ProductId, d.Quantity }).ToList(),
                    Reason = "Lỗi hệ thống khi lưu hóa đơn"
                };

                rollbackOk = await TryPostCompensationAsync(
                    client,
                    $"{InventoryServiceUrl}/api/inventory/rollback",
                    rollbackReq,
                    "rollback tồn kho sau lỗi lưu đơn",
                    order.OrderNumber);
            }

            await TryPersistFailedOrderAsync(order, "Lỗi hệ thống khi hoàn tất đơn hàng.");

            var message = rollbackOk
                ? "Đã xảy ra lỗi trong quá trình xử lý đơn hàng. Tồn kho đã được hoàn tác an toàn."
                : "Đã xảy ra lỗi trong quá trình xử lý đơn hàng. Hoàn tác tồn kho chưa xác nhận thành công, cần kiểm tra thủ công.";

            return ApiResponse<OrderDto>.Fail(message);
        }

        // BƯỚC 5: Hậu xử lý (khuyến mãi & điểm)
        if (!string.IsNullOrWhiteSpace(order.PromotionCode) && promoDiscount > 0)
        {
            await TryPostCompensationAsync(
                client,
                $"{PromotionServiceUrl}/api/promotions/record-usage",
                new
                {
                    PromoCode = order.PromotionCode,
                    OrderId = order.OrderNumber,
                    CustomerId = request.CustomerId?.ToString(),
                    DiscountAmount = promoDiscount
                },
                "ghi nhận lượt khuyến mãi",
                order.OrderNumber);
        }

        if (request.CustomerId is > 0 && !isBankingPending)
        {
            await TryAddCustomerPointsAsync(customerClient, request.CustomerId.Value, order.OrderNumber, order.TotalAmount, cancellationToken);
        }

        var successMsg = isBankingPending
            ? "Đã tạo đơn chuyển khoản QR. Vui lòng quét mã theo số tiền và xác nhận thanh toán."
            : "Tạo đơn hàng và thanh toán thành công!";

        return ApiResponse<OrderDto>.Ok(MapToDto(order), successMsg);
    }

    public async Task<ApiResponse<QrPaymentInfoDto>> GetOrderQrPaymentAsync(
        Guid orderId,
        int? customerScopeId,
        bool isCustomerOnly,
        CancellationToken cancellationToken = default)
    {
        var order = await _context.Orders
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken);

        if (order is null)
        {
            return ApiResponse<QrPaymentInfoDto>.Fail("Không tìm thấy đơn hàng.");
        }

        if (isCustomerOnly && (!customerScopeId.HasValue || order.CustomerId != customerScopeId.Value))
        {
            return ApiResponse<QrPaymentInfoDto>.Fail("Bạn không có quyền xem mã QR của đơn hàng này.");
        }

        if (order.Status == "Cancelled")
        {
            return ApiResponse<QrPaymentInfoDto>.Fail("Đơn hàng đã bị hủy, không thể tạo mã QR.");
        }

        var bankId = _config["VietQr:BankId"] ?? "MB";
        var accountNo = _config["VietQr:AccountNo"] ?? "0000000000";
        var accountName = _config["VietQr:AccountName"] ?? "MINIMART";
        var template = _config["VietQr:Template"] ?? "compact2";

        var amount = (long)Math.Round(order.TotalAmount, 0, MidpointRounding.AwayFromZero);
        var addInfoText = $"MM {order.OrderNumber}";
        var qrUrl =
            $"https://img.vietqr.io/image/{Uri.EscapeDataString(bankId)}-{Uri.EscapeDataString(accountNo)}-{Uri.EscapeDataString(template)}.png" +
            $"?amount={amount}&addInfo={Uri.EscapeDataString(addInfoText)}&accountName={Uri.EscapeDataString(accountName)}";

        return ApiResponse<QrPaymentInfoDto>.Ok(new QrPaymentInfoDto
        {
            OrderId = order.Id,
            OrderNumber = order.OrderNumber,
            Amount = order.TotalAmount,
            Currency = "VND",
            BankCode = bankId,
            AccountNumber = accountNo,
            AccountName = accountName,
            AddInfo = addInfoText,
            QrQuickLinkUrl = qrUrl,
            PaymentStatus = order.PaymentStatus
        });
    }

    public async Task<ApiResponse<OrderDto>> ConfirmPaymentAsync(
        Guid orderId,
        ConfirmPaymentRequestDto? request,
        string username,
        CancellationToken cancellationToken = default)
    {
        var order = await _context.Orders
            .Include(o => o.Details)
            .Include(o => o.Payments)
            .FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken);

        if (order is null)
        {
            return ApiResponse<OrderDto>.Fail("Không tìm thấy đơn hàng.");
        }

        if (order.Status == "Cancelled")
        {
            return ApiResponse<OrderDto>.Fail("Đơn hàng đã bị hủy, không thể xác nhận thanh toán.");
        }

        var now = DateTime.UtcNow;
        var pendingPayment = order.Payments.FirstOrDefault(p => p.Status == "Pending")
            ?? order.Payments.OrderByDescending(p => p.PaymentTime).FirstOrDefault();

        if (pendingPayment is null)
        {
            pendingPayment = new Payment
            {
                OrderId = order.Id,
                PaymentMethod = "Banking",
                Amount = order.TotalAmount,
                ProviderCode = "VIETQR",
                PaymentTime = now
            };
            order.Payments.Add(pendingPayment);
        }

        if (!string.IsNullOrWhiteSpace(request?.TransactionReference))
        {
            pendingPayment.TransactionReference = request.TransactionReference.Trim();
        }
        else if (string.IsNullOrWhiteSpace(pendingPayment.TransactionReference))
        {
            pendingPayment.TransactionReference = $"TXN-{now:yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..4].ToUpperInvariant()}";
        }

        pendingPayment.Status = "Success";
        pendingPayment.ConfirmedAt = now;

        var wasUnpaid = order.PaymentStatus != "Paid";
        order.PaymentStatus = "Paid";
        order.Status = "Confirmed";

        var confirmNote = string.IsNullOrWhiteSpace(request?.Note)
            ? $"Xác nhận thanh toán bởi {username} ({pendingPayment.TransactionReference})"
            : $"Xác nhận thanh toán bởi {username}: {request.Note.Trim()}";
        order.Notes = string.IsNullOrWhiteSpace(order.Notes) ? confirmNote : $"{order.Notes} | {confirmNote}";

        await _context.SaveChangesAsync(cancellationToken);

        if (wasUnpaid && order.CustomerId is > 0)
        {
            var customerClient = CreateInternalClient();
            await TryAddCustomerPointsAsync(customerClient, order.CustomerId.Value, order.OrderNumber, order.TotalAmount, cancellationToken);
        }

        return ApiResponse<OrderDto>.Ok(MapToDto(order), "Đã xác nhận thanh toán thành công.");
    }

    public async Task<ApiResponse<bool>> CancelOrderAsync(
        Guid orderId,
        string reason,
        CancellationToken cancellationToken = default)
    {
        var order = await _context.Orders
            .Include(o => o.Details)
            .Include(o => o.Payments)
            .FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken);

        if (order is null)
        {
            return ApiResponse<bool>.Fail("Không tìm thấy đơn hàng.");
        }

        if (order.Status == "Cancelled")
        {
            return ApiResponse<bool>.Fail("Đơn hàng này đã được hủy trước đó.");
        }

        var normalizedReason = string.IsNullOrWhiteSpace(reason) ? "Hủy đơn hàng" : reason.Trim();
        var client = _httpClientFactory.CreateClient(HttpClientName);
        var customerClient = CreateInternalClient();
        var warnings = new List<string>();

        if (order.Status is "Confirmed" or "Completed" or "Pending")
        {
            var rollbackReq = new
            {
                OrderId = order.OrderNumber,
                Items = order.Details.Select(d => new { d.ProductId, d.Quantity }).ToList(),
                Reason = normalizedReason
            };

            var invOk = await TryPostCompensationAsync(
                client,
                $"{InventoryServiceUrl}/api/inventory/rollback",
                rollbackReq,
                "hoàn kho khi hủy đơn",
                order.OrderNumber);

            if (!invOk) warnings.Add("hoàn kho");
        }

        if (!string.IsNullOrWhiteSpace(order.PromotionCode) && order.DiscountAmount > 0)
        {
            var promoOk = await TryPostCompensationAsync(
                client,
                $"{PromotionServiceUrl}/api/promotions/rollback-usage",
                new
                {
                    PromoCode = order.PromotionCode,
                    OrderId = order.OrderNumber
                },
                "hoàn khuyến mãi khi hủy đơn",
                order.OrderNumber);

            if (!promoOk) warnings.Add("hoàn khuyến mãi");
        }

        if (order.CustomerId is > 0)
        {
            var pointOk = await RollbackCustomerPointsSafeAsync(
                customerClient,
                order.CustomerId.Value,
                order.OrderNumber,
                normalizedReason,
                order.TotalAmount);

            if (!pointOk) warnings.Add("hoàn điểm");
        }

        order.Status = "Cancelled";
        if (order.PaymentStatus == "Paid")
        {
            order.PaymentStatus = "Refunded";
            foreach (var p in order.Payments.Where(x => x.Status == "Success"))
            {
                p.Status = "Refunded";
            }
        }
        else
        {
            foreach (var p in order.Payments.Where(x => x.Status == "Pending"))
            {
                p.Status = "Failed";
            }
        }

        order.Notes = string.IsNullOrWhiteSpace(order.Notes)
            ? $"Đã hủy đơn: {normalizedReason}"
            : $"{order.Notes} | Đã hủy đơn: {normalizedReason}";

        await _context.SaveChangesAsync(cancellationToken);

        if (warnings.Count > 0)
        {
            return ApiResponse<bool>.Ok(
                true,
                $"Đã hủy đơn hàng, nhưng cần kiểm tra thủ công bước: {string.Join(", ", warnings)}.");
        }

        return ApiResponse<bool>.Ok(true, "Hủy đơn hàng và hoàn trả tài nguyên thành công.");
    }

    private async Task TryAddCustomerPointsAsync(
        HttpClient customerClient,
        int customerId,
        string orderNumber,
        decimal orderTotal,
        CancellationToken cancellationToken)
    {
        try
        {
            using var earnRes = await customerClient.PostAsJsonAsync(
                $"{CustomerServiceUrl}/api/customers/{customerId}/points/add",
                new { OrderId = orderNumber, OrderTotal = orderTotal },
                cancellationToken);

            if (!earnRes.IsSuccessStatusCode)
            {
                _logger.LogError(
                    "Không thể cộng điểm cho đơn hàng OrderNumber={OrderNumber}, CustomerId={CustomerId}, StatusCode={StatusCode}.",
                    orderNumber, customerId, (int)earnRes.StatusCode);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi ngoại lệ khi cộng điểm cho OrderNumber={OrderNumber}, CustomerId={CustomerId}.", orderNumber, customerId);
        }
    }

    private async Task TryPersistFailedOrderAsync(Order order, string reason)
    {
        try
        {
            order.Status = "Failed";
            order.PaymentStatus = "Failed";
            order.Notes = string.IsNullOrWhiteSpace(order.Notes)
                ? $"Thất bại: {reason}"
                : $"{order.Notes} | Thất bại: {reason}";

            var entry = _context.Entry(order);
            if (entry.State == EntityState.Detached)
            {
                _context.Orders.Add(order);
            }

            await _context.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Không thể lưu trạng thái Failed cho đơn {OrderNumber}", order.OrderNumber);
        }
    }

    private async Task<PromoCalculateResultTempDto> CalculatePromotionAsync(
        HttpClient client,
        string promoCode,
        decimal orderTotal,
        string? customerId,
        CancellationToken cancellationToken)
    {
        using var response = await client.PostAsJsonAsync(
            $"{PromotionServiceUrl}/api/promotions/calculate",
            new { PromoCode = promoCode, OrderTotal = orderTotal, CustomerId = customerId },
            cancellationToken);

        var result = await response.Content.ReadFromJsonAsync<ApiResponse<PromoCalculateResultTempDto>>(cancellationToken);
        if (!response.IsSuccessStatusCode || result is not { Success: true })
        {
            if ((int)response.StatusCode >= 500)
            {
                throw new HttpRequestException($"Promotion Service trả về HTTP {(int)response.StatusCode} khi kiểm tra mã.");
            }

            return new PromoCalculateResultTempDto
            {
                IsValid = false,
                Message = result?.Message ?? $"Mã khuyến mãi '{promoCode}' không hợp lệ."
            };
        }

        return result.Data ?? throw new InvalidOperationException("Promotion Service không trả dữ liệu khi tính khuyến mãi.");
    }

    private async Task<(string PromoCode, decimal DiscountAmount)?> CalculateBestPromotionAsync(
        HttpClient client,
        decimal orderTotal,
        string? customerId,
        CancellationToken cancellationToken)
    {
        using var response = await client.GetAsync($"{PromotionServiceUrl}/api/promotions?activeOnly=true", cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"Promotion Service trả về HTTP {(int)response.StatusCode} khi tải ưu đãi đang hoạt động.");
        }

        var promotions = await response.Content.ReadFromJsonAsync<ApiResponse<List<PromotionTempDto>>>(cancellationToken);
        if (promotions is not { Success: true, Data: not null })
        {
            throw new InvalidOperationException(promotions?.Message ?? "Promotion Service trả về danh sách ưu đãi không hợp lệ.");
        }

        (string PromoCode, decimal DiscountAmount)? best = null;
        foreach (var promotion in promotions.Data
                     .Where(promotion => promotion.MinOrderAmount <= orderTotal)
                     .OrderBy(promotion => promotion.Code, StringComparer.OrdinalIgnoreCase))
        {
            var calculated = await CalculatePromotionAsync(client, promotion.Code, orderTotal, customerId, cancellationToken);
            if (!calculated.IsValid || calculated.DiscountAmount <= 0)
                continue;

            if (best is null ||
                calculated.DiscountAmount > best.Value.DiscountAmount ||
                (calculated.DiscountAmount == best.Value.DiscountAmount &&
                 string.Compare(promotion.Code, best.Value.PromoCode, StringComparison.OrdinalIgnoreCase) < 0))
            {
                best = (promotion.Code, calculated.DiscountAmount);
            }
        }

        return best;
    }

    private async Task<bool> TryPostCompensationAsync<T>(
        HttpClient client,
        string url,
        T payload,
        string actionName,
        string orderNumber)
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var res = await client.PostAsJsonAsync(url, payload, cts.Token);
            if (!res.IsSuccessStatusCode)
            {
                _logger.LogWarning("Bước {ActionName} cho đơn {OrderNumber} trả HTTP {StatusCode} từ {Url}", actionName, orderNumber, (int)res.StatusCode, url);
                return false;
            }
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi thực hiện {ActionName} cho đơn {OrderNumber} tới {Url}", actionName, orderNumber, url);
            return false;
        }
    }

    private Task<bool> RollbackInventorySafeAsync(HttpClient client, Order order, string reason) =>
        TryPostCompensationAsync(
            client,
            $"{InventoryServiceUrl}/api/inventory/rollback",
            new
            {
                OrderId = order.OrderNumber,
                Items = order.Details.Select(detail => new { detail.ProductId, detail.Quantity }).ToList(),
                Reason = reason
            },
            "rollback tồn kho sau lỗi xử lý đơn",
            order.OrderNumber);

    private static string? NormalizePaymentMethod(string? method)
    {
        if (string.IsNullOrWhiteSpace(method)) return "Cash";
        return method.Trim().ToLowerInvariant() switch
        {
            "cash" => "Cash",
            "banking" => "Banking",
            "card" => "Card",
            _ => null
        };
    }

    private async Task<bool> RollbackCustomerPointsSafeAsync(
        HttpClient customerClient,
        int customerId,
        string orderNumber,
        string reason,
        decimal? orderTotal = null)
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            using var res = await customerClient.PostAsJsonAsync(
                $"{CustomerServiceUrl}/api/customers/{customerId}/points/rollback",
                new { OrderId = orderNumber, Reason = reason, OrderTotal = orderTotal },
                cts.Token);

            if (!res.IsSuccessStatusCode)
            {
                _logger.LogError("Lỗi hoàn điểm cho OrderNumber={OrderNumber}, CustomerId={CustomerId}, StatusCode={StatusCode}.", orderNumber, customerId, (int)res.StatusCode);
                return false;
            }
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi ngoại lệ khi hoàn điểm cho OrderNumber={OrderNumber}, CustomerId={CustomerId}.", orderNumber, customerId);
            return false;
        }
    }

    private HttpClient CreateInternalClient()
    {
        var client = _httpClientFactory.CreateClient(HttpClientName);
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
            CardLast4 = p.CardLast4,
            CardBrand = p.CardBrand,
            ProviderCode = p.ProviderCode,
            Status = p.Status,
            PaymentTime = p.PaymentTime,
            ConfirmedAt = p.ConfirmedAt
        }).ToList()
    };
}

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
    public string Message { get; set; } = string.Empty;
}

public class PromotionTempDto
{
    public string Code { get; set; } = string.Empty;
    public decimal MinOrderAmount { get; set; }
}

public class DeductStockTempDto
{
    public List<DeductStockAllocationTempDto> Allocations { get; set; } = new();
}

public class DeductStockAllocationTempDto
{
    public int ProductId { get; set; }
    public int BatchId { get; set; }
    public string BatchCode { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public int AppliedDiscountPercent { get; set; }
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