using System.Globalization;
using System.Net.Http.Json;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniMart.Shared.Constants;
using MiniMart.Shared.Extensions;
using MiniMart.Shared.Responses;
using MiniMart.Shared.Security;
using OrderService.Data;
using OrderService.DTOs;
using OrderService.Services;

namespace OrderService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class OrdersController : ControllerBase
{
    private const string HttpClientName = "MiniMartServices";
    private static readonly TimeSpan VietnamUtcOffset = TimeSpan.FromHours(7);

    private readonly OrderDbContext _context;
    private readonly IOrderOrchestrationService _orchestrationService;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _config;

    public OrdersController(
        OrderDbContext context,
        IOrderOrchestrationService orchestrationService,
        IHttpClientFactory httpClientFactory,
        IConfiguration config)
    {
        _context = context;
        _orchestrationService = orchestrationService;
        _httpClientFactory = httpClientFactory;
        _config = config;
    }

    [InternalOrRoles(RoleConstants.Admin, RoleConstants.Cashier, RoleConstants.Customer)]
    [HttpGet]
    public async Task<ActionResult<PagedResponse<OrderDto>>> GetOrders(
        [FromQuery] string? status,
        [FromQuery] string? search,
        [FromQuery] int? customerId,
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        if (!DateRangeHelper.TryNormalizeUtcRange(fromDate, toDate, out var fromUtc, out var toExclusiveUtc, out var dateError))
        {
            return BadRequest(ApiResponse<object>.Fail(dateError!));
        }

        if (User.Identity?.IsAuthenticated == true && User.IsInRole(RoleConstants.Customer))
        {
            var resolvedCustomerId = await ResolveCurrentCustomerIdAsync(cancellationToken);
            if (!resolvedCustomerId.HasValue)
            {
                return Ok(PagedResponse<OrderDto>.Create(new List<OrderDto>(), 0, page, pageSize));
            }
            customerId = resolvedCustomerId.Value;
        }

        var query = _context.Orders
            .AsNoTracking()
            .Include(o => o.Details)
            .Include(o => o.Payments)
            .AsQueryable();

        if (fromUtc.HasValue) query = query.Where(o => o.CreatedAt >= fromUtc.Value);
        if (toExclusiveUtc.HasValue) query = query.Where(o => o.CreatedAt < toExclusiveUtc.Value);

        if (!string.IsNullOrWhiteSpace(status))
        {
            var normalizedStatus = status.Trim().ToLower();
            query = query.Where(o => o.Status.ToLower() == normalizedStatus);
        }

        if (customerId.HasValue && customerId.Value > 0)
        {
            query = query.Where(o => o.CustomerId == customerId.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            query = query.Where(o =>
                o.OrderNumber.ToLower().Contains(s) ||
                o.CustomerName.ToLower().Contains(s) ||
                o.CustomerPhone.Contains(s));
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(o => o.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(o => new OrderDto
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
                    TotalPrice = d.UnitPrice * d.Quantity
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
            })
            .ToListAsync(cancellationToken);

        return Ok(PagedResponse<OrderDto>.Create(items, total, page, pageSize));
    }

    [InternalOrRoles(RoleConstants.Admin, RoleConstants.Cashier, RoleConstants.Customer)]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<OrderDto>>> GetOrderById(Guid id, CancellationToken cancellationToken = default)
    {
        var o = await _context.Orders
            .AsNoTracking()
            .Include(x => x.Details)
            .Include(x => x.Payments)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        if (o == null)
        {
            return NotFound(ApiResponse<OrderDto>.Fail("Không tìm thấy đơn hàng."));
        }

        if (User.Identity?.IsAuthenticated == true && User.IsInRole(RoleConstants.Customer))
        {
            var resolvedCustomerId = await ResolveCurrentCustomerIdAsync(cancellationToken);
            if (!resolvedCustomerId.HasValue || o.CustomerId != resolvedCustomerId.Value)
            {
                return StatusCode(403, ApiResponse<OrderDto>.Fail("Bạn không có quyền xem đơn hàng này."));
            }
        }

        var dto = new OrderDto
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
                TotalPrice = d.UnitPrice * d.Quantity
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

        return Ok(ApiResponse<OrderDto>.Ok(dto));
    }

    [InternalOrRoles(RoleConstants.Admin, RoleConstants.Cashier, RoleConstants.Customer)]
    [HttpGet("{id:guid}/qr")]
    public async Task<ActionResult<ApiResponse<QrPaymentInfoDto>>> GetOrderQr(Guid id, CancellationToken cancellationToken = default)
    {
        int? customerScopeId = null;
        var isCustomerOnly = User.Identity?.IsAuthenticated == true &&
                             User.IsInRole(RoleConstants.Customer) &&
                             !User.IsInRole(RoleConstants.Admin) &&
                             !User.IsInRole(RoleConstants.Cashier);

        if (isCustomerOnly)
        {
            customerScopeId = await ResolveCurrentCustomerIdAsync(cancellationToken);
        }

        var result = await _orchestrationService.GetOrderQrPaymentAsync(id, customerScopeId, isCustomerOnly, cancellationToken);
        if (!result.Success)
        {
            if (result.Message.Contains("quyền", StringComparison.OrdinalIgnoreCase))
                return StatusCode(403, result);
            if (result.Message.Contains("Không tìm thấy", StringComparison.OrdinalIgnoreCase))
                return NotFound(result);
            return BadRequest(result);
        }

        return Ok(result);
    }

    [InternalOrRoles(RoleConstants.Admin, RoleConstants.Cashier, RoleConstants.Customer)]
    [HttpPost]
    public async Task<ActionResult<ApiResponse<OrderDto>>> CreateOrder(
        [FromBody] CreateOrderRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (User.Identity?.IsAuthenticated == true && User.IsInRole(RoleConstants.Customer))
        {
            var resolvedCustomerId = await ResolveCurrentCustomerIdAsync(cancellationToken);
            if (!resolvedCustomerId.HasValue)
            {
                return StatusCode(403, ApiResponse<OrderDto>.Fail("Không xác định được hồ sơ khách hàng hợp lệ."));
            }
            request.CustomerId = resolvedCustomerId.Value;
        }

        var username = User.FindFirstValue(ClaimTypes.Name)
            ?? User.FindFirstValue("username")
            ?? "Thu Ngân";

        var result = await _orchestrationService.ProcessOrderCheckoutAsync(request, username, cancellationToken);
        if (!result.Success)
        {
            return BadRequest(result);
        }

        return Ok(result);
    }

    [InternalOrRoles(RoleConstants.Admin, RoleConstants.Cashier)]
    [HttpPost("{id:guid}/confirm-payment")]
    public async Task<ActionResult<ApiResponse<OrderDto>>> ConfirmPayment(
        Guid id,
        [FromBody] ConfirmPaymentRequestDto? request,
        CancellationToken cancellationToken = default)
    {
        var username = User.FindFirstValue(ClaimTypes.Name)
            ?? User.FindFirstValue("username")
            ?? "Thu Ngân";

        var result = await _orchestrationService.ConfirmPaymentAsync(id, request, username, cancellationToken);
        if (!result.Success)
        {
            return BadRequest(result);
        }

        return Ok(result);
    }

    [InternalOrRoles(RoleConstants.Admin, RoleConstants.Cashier)]
    [HttpPost("{id:guid}/cancel")]
    public async Task<ActionResult<ApiResponse<bool>>> CancelOrder(
        Guid id,
        [FromBody] CancelOrderRequestDto? request,
        CancellationToken cancellationToken = default)
    {
        var reason = string.IsNullOrWhiteSpace(request?.Reason) ? "Khách hàng yêu cầu hủy đơn" : request.Reason;
        var result = await _orchestrationService.CancelOrderAsync(id, reason, cancellationToken);
        if (!result.Success)
        {
            return BadRequest(result);
        }

        return Ok(result);
    }

    [InternalOrRoles(RoleConstants.Admin, RoleConstants.Cashier)]
    [HttpGet("stats/revenue")]
    public async Task<ActionResult<ApiResponse<List<RevenueBreakdownStatDto>>>> GetRevenueStats(
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null,
        [FromQuery] string groupBy = "day",
        [FromQuery] string? createdBy = null,
        CancellationToken cancellationToken = default)
    {
        if (!DateRangeHelper.TryNormalizeUtcRange(fromDate, toDate, out var fromUtc, out var toExclusiveUtc, out var dateError))
        {
            return BadRequest(ApiResponse<List<RevenueBreakdownStatDto>>.Fail(dateError!));
        }

        var mode = groupBy.Trim().ToLowerInvariant();
        if (mode is not ("day" or "week" or "month" or "year"))
        {
            return BadRequest(ApiResponse<List<RevenueBreakdownStatDto>>.Fail("Tham số groupBy chỉ hỗ trợ: day, week, month, year."));
        }

        var query = BuildValidPaidOrdersQuery(fromUtc, toExclusiveUtc)
            .Include(o => o.Payments)
            .AsQueryable();

        var isAdmin = User.Identity?.IsAuthenticated == true && User.IsInRole(RoleConstants.Admin);
        if (!isAdmin)
        {
            var currentUser = User.FindFirstValue(ClaimTypes.Name) ?? User.FindFirstValue("username");
            if (!string.IsNullOrWhiteSpace(currentUser))
            {
                query = query.Where(o => o.CreatedBy == currentUser);
            }
        }
        else if (!string.IsNullOrWhiteSpace(createdBy))
        {
            query = query.Where(o => o.CreatedBy == createdBy.Trim());
        }

        var validOrders = await query
            .Select(o => new
            {
                o.CreatedAt,
                o.SubTotal,
                o.DiscountAmount,
                o.TotalAmount,
                Methods = o.Payments.Where(p => p.Status == "Success").Select(p => p.PaymentMethod).ToList()
            })
            .ToListAsync(cancellationToken);

        var grouped = validOrders
            .GroupBy(o => FormatPeriod(o.CreatedAt, mode))
            .OrderBy(g => g.Key)
            .Select(g => new RevenueBreakdownStatDto
            {
                Period = g.Key,
                OrderCount = g.Count(),
                GrossAmount = g.Sum(x => x.SubTotal),
                DiscountAmount = g.Sum(x => x.DiscountAmount),
                Revenue = g.Sum(x => x.TotalAmount),
                CashRevenue = g.Where(x => x.Methods.Contains("Cash")).Sum(x => x.TotalAmount),
                BankingRevenue = g.Where(x => x.Methods.Contains("Banking")).Sum(x => x.TotalAmount),
                CardRevenue = g.Where(x => x.Methods.Contains("Card")).Sum(x => x.TotalAmount)
            })
            .ToList();

        return Ok(ApiResponse<List<RevenueBreakdownStatDto>>.Ok(grouped));
    }

    [InternalOrRoles(RoleConstants.Admin)]
    [HttpGet("stats/best-selling")]
    public async Task<ActionResult<ApiResponse<List<BestSellingStatDto>>>> GetBestSellingStats(
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null,
        [FromQuery] int top = 20,
        CancellationToken cancellationToken = default)
    {
        if (!DateRangeHelper.TryNormalizeUtcRange(fromDate, toDate, out var fromUtc, out var toExclusiveUtc, out var dateError))
        {
            return BadRequest(ApiResponse<List<BestSellingStatDto>>.Fail(dateError!));
        }

        var limit = Math.Clamp(top, 1, 200);
        var validOrderIds = BuildValidPaidOrdersQuery(fromUtc, toExclusiveUtc).Select(o => o.Id);

        var items = await _context.OrderDetails
            .AsNoTracking()
            .Where(d => validOrderIds.Contains(d.OrderId))
            .GroupBy(d => d.ProductId)
            .Select(g => new BestSellingStatDto
            {
                ProductId = g.Key,
                ProductName = g.Select(x => x.ProductName).FirstOrDefault() ?? string.Empty,
                QuantitySold = g.Sum(x => x.Quantity),
                Revenue = g.Sum(x => x.UnitPrice * x.Quantity),
                CostAmount = null
            })
            .OrderByDescending(x => x.QuantitySold)
            .ThenByDescending(x => x.Revenue)
            .Take(limit)
            .ToListAsync(cancellationToken);

        return Ok(ApiResponse<List<BestSellingStatDto>>.Ok(items));
    }

    [InternalOrRoles(RoleConstants.Admin)]
    [HttpGet("stats/customers")]
    public async Task<ActionResult<ApiResponse<CustomerOrderStatsResponseDto>>> GetCustomerStats(
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null,
        CancellationToken cancellationToken = default)
    {
        if (!DateRangeHelper.TryNormalizeUtcRange(fromDate, toDate, out var fromUtc, out var toExclusiveUtc, out var dateError))
        {
            return BadRequest(ApiResponse<CustomerOrderStatsResponseDto>.Fail(dateError!));
        }

        var validOrders = BuildValidPaidOrdersQuery(fromUtc, toExclusiveUtc);
        var walkInCount = await validOrders.CountAsync(o => !o.CustomerId.HasValue || o.CustomerId.Value <= 0, cancellationToken);

        var customers = await validOrders
            .Where(o => o.CustomerId.HasValue && o.CustomerId.Value > 0)
            .GroupBy(o => o.CustomerId!.Value)
            .Select(g => new CustomerOrderStatItemDto
            {
                CustomerId = g.Key,
                OrderCount = g.Count(),
                TotalPaid = g.Sum(x => x.TotalAmount)
            })
            .OrderByDescending(x => x.TotalPaid)
            .ToListAsync(cancellationToken);

        return Ok(ApiResponse<CustomerOrderStatsResponseDto>.Ok(new CustomerOrderStatsResponseDto
        {
            WalkInOrderCount = walkInCount,
            Customers = customers
        }));
    }

    private IQueryable<Models.Order> BuildValidPaidOrdersQuery(DateTime? fromUtc, DateTime? toExclusiveUtc)
    {
        var query = _context.Orders
            .AsNoTracking()
            .Where(o => (o.Status == "Confirmed" || o.Status == "Completed") && o.PaymentStatus == "Paid");

        if (fromUtc.HasValue) query = query.Where(o => o.CreatedAt >= fromUtc.Value);
        if (toExclusiveUtc.HasValue) query = query.Where(o => o.CreatedAt < toExclusiveUtc.Value);

        return query;
    }

    private static string FormatPeriod(DateTime utcDate, string mode)
    {
        var vnTime = DateTime.SpecifyKind(utcDate, DateTimeKind.Utc) + VietnamUtcOffset;
        return mode switch
        {
            "day" => vnTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            "week" => $"{ISOWeek.GetYear(vnTime)}-W{ISOWeek.GetWeekOfYear(vnTime):D2}",
            "month" => vnTime.ToString("yyyy-MM", CultureInfo.InvariantCulture),
            "year" => vnTime.ToString("yyyy", CultureInfo.InvariantCulture),
            _ => vnTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
        };
    }

    private async Task<int?> ResolveCurrentCustomerIdAsync(CancellationToken cancellationToken = default)
    {
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdValue, out var userId))
        {
            return null;
        }

        try
        {
            var customerServiceUrl = _config["Services:CustomerServiceUrl"] ?? "http://localhost:5006";
            var client = _httpClientFactory.CreateClient(HttpClientName);
            var internalKey = _config["InternalApi:Key"];
            if (!string.IsNullOrWhiteSpace(internalKey))
            {
                client.DefaultRequestHeaders.Remove(InternalOrRolesAttribute.HeaderName);
                client.DefaultRequestHeaders.Add(InternalOrRolesAttribute.HeaderName, internalKey);
            }

            var res = await client.GetFromJsonAsync<ApiResponse<CustomerLookupTempDto>>(
                $"{customerServiceUrl}/api/customers/by-user/{userId}",
                cancellationToken);
            return res is { Success: true, Data: not null } ? res.Data.Id : null;
        }
        catch
        {
            return null;
        }
    }

    private sealed class CustomerLookupTempDto
    {
        public int Id { get; set; }
    }
}