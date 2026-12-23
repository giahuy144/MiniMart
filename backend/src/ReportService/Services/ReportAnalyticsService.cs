using System.Globalization;
using System.Net.Http.Json;
using Microsoft.Extensions.Caching.Memory;
using MiniMart.Shared.Responses;
using ReportService.DTOs;

namespace ReportService.Services;

/// <summary>
/// Dịch vụ gọi các microservice nguồn qua API để tổng hợp 5 loại báo cáo.
/// </summary>
public class ReportAnalyticsService : IReportAnalyticsService
{
    public const string OrderClientName = "OrderService";
    public const string InventoryClientName = "InventoryService";
    public const string ProductClientName = "ProductService";
    public const string PromotionClientName = "PromotionService";
    public const string CustomerClientName = "CustomerService";

    private const int ProductBatchSize = 200;
    private const int CustomerLookupBatchSize = 500;
    private static readonly TimeSpan ProductCacheTtl = TimeSpan.FromSeconds(60);

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<ReportAnalyticsService> _logger;
    private readonly IMemoryCache? _cache;

    public ReportAnalyticsService(
        IHttpClientFactory httpClientFactory,
        ILogger<ReportAnalyticsService> logger,
        IMemoryCache? cache = null)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
        _cache = cache;
    }

    public async Task<ReportServiceResult<RevenueReportDto>> GetRevenueReportAsync(ReportQueryDto query, CancellationToken ct = default)
    {
        if (!TryResolveUtcRange(query.FromDate, query.ToDate, out var fromUtc, out var toUtc, out var rangeError))
        {
            return FailResult<RevenueReportDto>(400, rangeError!);
        }

        var groupBy = string.IsNullOrWhiteSpace(query.GroupBy) ? "day" : query.GroupBy.Trim().ToLowerInvariant();
        var url = $"api/orders/stats/revenue?fromDate={FormatUtc(fromUtc)}&toDate={FormatUtc(toUtc)}&groupBy={Uri.EscapeDataString(groupBy)}";

        var stats = await GetAsync<ApiResponse<List<OrderRevenueStatTempDto>>>(OrderClientName, url, ct);
        if (stats == null || !stats.Success || stats.Data == null)
        {
            return FailResult<RevenueReportDto>(503, "Dịch vụ đơn hàng tạm thời không khả dụng. Vui lòng thử lại sau.");
        }

        var items = stats.Data.Select(x => new RevenuePeriodItemDto
        {
            Period = x.Period,
            OrderCount = x.OrderCount,
            GrossAmount = x.GrossAmount,
            DiscountAmount = x.DiscountAmount,
            Revenue = x.Revenue
        }).ToList();

        var totalOrders = items.Sum(x => x.OrderCount);
        var totalRevenue = items.Sum(x => x.Revenue);
        var warnings = new List<string>();
        bool isPartial = false;
        decimal? estimatedProfit = null;
        decimal? disposalLossAmount = null;

        if (totalOrders == 0)
        {
            estimatedProfit = 0m;
        }
        else
        {
            // Lấy tối đa 200 sản phẩm bán trong kỳ (giới hạn tối đa của OrderService /stats/best-selling)
            var bestUrl = $"api/orders/stats/best-selling?fromDate={FormatUtc(fromUtc)}&toDate={FormatUtc(toUtc)}&top=200";
            var bestRes = await GetAsync<ApiResponse<List<OrderBestSellingTempDto>>>(OrderClientName, bestUrl, ct);
            if (bestRes is { Success: true, Data: not null } && bestRes.Data.Count > 0)
            {
                bool hitOrderLimit = bestRes.Data.Count >= 200;
                var productIds = bestRes.Data.Select(x => x.ProductId).Distinct().ToList();
                var (products, productOk) = await FetchProductsByIdsAsync(productIds, ct);

                if (productOk)
                {
                    var costMap = products.ToDictionary(p => p.Id, p => p.CostPrice);
                    var invalidCostProductIds = bestRes.Data
                        .Where(s => !costMap.TryGetValue(s.ProductId, out var c) || c <= 0m)
                        .Select(s => s.ProductId)
                        .Distinct()
                        .ToList();

                    if (invalidCostProductIds.Count > 0)
                    {
                        estimatedProfit = null;
                        isPartial = true;
                        warnings.Add($"Có {invalidCostProductIds.Count} sản phẩm đã bán chưa có giá vốn thực tế (CostPrice <= 0); tạm ẩn lợi nhuận ước tính để tránh sai lệch.");
                    }
                    else
                    {
                        decimal totalCost = bestRes.Data.Sum(s => costMap[s.ProductId] * s.QuantitySold);
                        estimatedProfit = totalRevenue - totalCost;
                        warnings.Add("Lợi nhuận là ước tính theo tổng doanh thu thực trả trừ tổng (số lượng x giá vốn hiện tại).");
                    }

                    if (hitOrderLimit)
                    {
                        isPartial = true;
                        warnings.Add("Danh sách sản phẩm bán trong kỳ chạm giới hạn tối đa 200 của OrderService; lợi nhuận ước tính có thể chưa bao gồm các sản phẩm ngoài top 200.");
                    }
                }
                else
                {
                    isPartial = true;
                    warnings.Add("Không thể kết nối ProductService để lấy giá vốn; tạm ẩn lợi nhuận ước tính.");
                }
            }
            else if (bestRes == null || !bestRes.Success)
            {
                isPartial = true;
                warnings.Add("Không thể lấy chi tiết sản phẩm bán để ước tính lợi nhuận.");
            }
            else
            {
                estimatedProfit = totalRevenue;
            }
        }

        var disposalLossUrl =
            $"api/inventory/reports/disposal-loss?from={FormatUtc(fromUtc)}&to={FormatUtc(toUtc)}";
        var disposalLossResponse =
            await GetAsync<ApiResponse<DisposalLossReportSourceDto>>(InventoryClientName, disposalLossUrl, ct);
        if (disposalLossResponse is { Success: true, Data: not null })
        {
            disposalLossAmount = disposalLossResponse.Data.TotalLoss;
            if (estimatedProfit.HasValue)
                estimatedProfit -= disposalLossAmount.Value;
        }
        else
        {
            estimatedProfit = null;
            isPartial = true;
            warnings.Add("Không thể lấy chi phí thất thoát hàng hủy; tạm ẩn lợi nhuận ước tính.");
        }

        var dto = new RevenueReportDto
        {
            TotalOrderCount = totalOrders,
            TotalGrossAmount = items.Sum(x => x.GrossAmount),
            TotalDiscountAmount = items.Sum(x => x.DiscountAmount),
            TotalRevenue = totalRevenue,
            DisposalLossAmount = disposalLossAmount,
            AverageOrderValue = totalOrders > 0 ? Math.Round(totalRevenue / totalOrders, 2) : 0m,
            EstimatedProfit = estimatedProfit,
            Items = items
        };

        return OkResult(dto, fromUtc, toUtc, warnings, isPartial);
    }

    public async Task<ReportServiceResult<BestSellingReportDto>> GetBestSellingReportAsync(ReportQueryDto query, CancellationToken ct = default)
    {
        if (!TryResolveUtcRange(query.FromDate, query.ToDate, out var fromUtc, out var toUtc, out var rangeError))
        {
            return FailResult<BestSellingReportDto>(400, rangeError!);
        }

        var fetchTop = query.CategoryId.HasValue ? 200 : query.Top;
        var url = $"api/orders/stats/best-selling?fromDate={FormatUtc(fromUtc)}&toDate={FormatUtc(toUtc)}&top={fetchTop}";

        var bestRes = await GetAsync<ApiResponse<List<OrderBestSellingTempDto>>>(OrderClientName, url, ct);
        if (bestRes == null || !bestRes.Success || bestRes.Data == null)
        {
            return FailResult<BestSellingReportDto>(503, "Dịch vụ đơn hàng tạm thời không khả dụng. Vui lòng thử lại sau.");
        }

        var warnings = new List<string>();
        bool isPartial = false;
        var productMap = new Dictionary<int, ProductTempDto>();

        if (bestRes.Data.Count > 0)
        {
            var ids = bestRes.Data.Select(x => x.ProductId).Distinct().ToList();
            var (products, productOk) = await FetchProductsByIdsAsync(ids, ct);
            if (productOk)
            {
                productMap = products.ToDictionary(p => p.Id);
            }
            else
            {
                isPartial = true;
                warnings.Add(query.CategoryId.HasValue
                    ? "Không thể kết nối ProductService; không thể lọc theo danh mục sản phẩm."
                    : "Không thể kết nối ProductService; dữ liệu thiếu thông tin danh mục.");
            }
        }

        var mapped = bestRes.Data.Select(item =>
        {
            productMap.TryGetValue(item.ProductId, out var prod);
            return new BestSellingProductDto
            {
                ProductId = item.ProductId,
                ProductName = item.ProductName,
                CategoryId = prod?.CategoryId,
                CategoryName = prod?.CategoryName ?? string.Empty,
                QuantitySold = item.QuantitySold,
                Revenue = item.Revenue
            };
        }).ToList();

        if (query.CategoryId.HasValue && !isPartial)
        {
            if (bestRes.Data.Count >= 200)
            {
                isPartial = true;
                warnings.Add("OrderService giới hạn tối đa 200 sản phẩm mỗi truy vấn; kết quả lọc theo danh mục chỉ xét trong top 200 sản phẩm bán chạy nhất kỳ.");
            }
            mapped = mapped.Where(x => x.CategoryId == query.CategoryId.Value).ToList();
        }

        var topItems = mapped.Take(query.Top).ToList();
        var categorySummaries = isPartial
            ? new List<CategorySalesSummaryDto>()
            : topItems
                .GroupBy(x => new { x.CategoryId, x.CategoryName })
                .Select(g => new CategorySalesSummaryDto
                {
                    CategoryId = g.Key.CategoryId,
                    CategoryName = string.IsNullOrWhiteSpace(g.Key.CategoryName) ? "Khác" : g.Key.CategoryName,
                    QuantitySold = g.Sum(x => x.QuantitySold),
                    Revenue = g.Sum(x => x.Revenue)
                })
                .OrderByDescending(x => x.Revenue)
                .ToList();

        return OkResult(new BestSellingReportDto
        {
            Items = topItems,
            CategorySummaries = categorySummaries
        }, fromUtc, toUtc, warnings, isPartial);
    }

    public async Task<ReportServiceResult<InventoryReportDto>> GetInventoryReportAsync(ReportQueryDto query, CancellationToken ct = default)
    {
        if (!TryResolveUtcRange(query.FromDate, query.ToDate, out var fromUtc, out var toUtc, out var rangeError))
        {
            return FailResult<InventoryReportDto>(400, rangeError!);
        }

        var stockPage = Math.Max(1, query.Page);
        var stockPageSize = Math.Clamp(query.PageSize, 1, 100);
        var txPage = Math.Max(1, query.TransactionPage);
        var txPageSize = Math.Clamp(query.TransactionPageSize, 1, 100);

        var stockUrl = $"api/inventory/reports/stock?page={stockPage}&pageSize={stockPageSize}";
        if (query.LowStockOnly.HasValue)
        {
            stockUrl += $"&lowStockOnly={query.LowStockOnly.Value.ToString().ToLowerInvariant()}";
        }
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            stockUrl += $"&search={Uri.EscapeDataString(query.Search.Trim())}";
        }

        var txUrl = $"api/inventory/reports/transactions?fromDate={FormatUtc(fromUtc)}&toDate={FormatUtc(toUtc)}&page={txPage}&pageSize={txPageSize}";

        var stockTask = GetAsync<PagedResponse<StockItemReportDto>>(InventoryClientName, stockUrl, ct);
        var txTask = GetAsync<PagedResponse<StockTransactionReportDto>>(InventoryClientName, txUrl, ct);
        await Task.WhenAll(stockTask, txTask);

        var stockRes = stockTask.Result;
        var txRes = txTask.Result;
        if (stockRes == null || !stockRes.Success || txRes == null || !txRes.Success)
        {
            return FailResult<InventoryReportDto>(503, "Dịch vụ kho hàng tạm thời không khả dụng. Vui lòng thử lại sau.");
        }

        var stocks = stockRes.Data ?? new List<StockItemReportDto>();
        var transactions = txRes.Data ?? new List<StockTransactionReportDto>();

        var dto = new InventoryReportDto
        {
            StatusNote = "Tồn kho là trạng thái tại thời điểm truy vấn.",
            StockPage = stockRes.Page,
            StockPageSize = stockRes.PageSize,
            StockTotalItems = stockRes.TotalItems,
            LowStockItemsCount = stocks.Count(s => s.IsLowStock),
            Stocks = stocks,
            TransactionPage = txRes.Page,
            TransactionPageSize = txRes.PageSize,
            TransactionTotalItems = txRes.TotalItems,
            Transactions = transactions
        };

        return OkResult(dto, fromUtc, toUtc, new List<string>(), isPartial: false);
    }

    public async Task<ReportServiceResult<PromotionReportDto>> GetPromotionsReportAsync(ReportQueryDto query, CancellationToken ct = default)
    {
        if (!TryResolveUtcRange(query.FromDate, query.ToDate, out var fromUtc, out var toUtc, out var rangeError))
        {
            return FailResult<PromotionReportDto>(400, rangeError!);
        }

        var url = $"api/promotions/usages/stats?fromDate={FormatUtc(fromUtc)}&toDate={FormatUtc(toUtc)}";
        var res = await GetAsync<ApiResponse<List<PromotionStatItemDto>>>(PromotionClientName, url, ct);
        if (res == null || !res.Success || res.Data == null)
        {
            return FailResult<PromotionReportDto>(503, "Dịch vụ khuyến mãi tạm thời không khả dụng. Vui lòng thử lại sau.");
        }

        var items = res.Data;
        var dto = new PromotionReportDto
        {
            TotalUsageCount = items.Sum(x => x.UsageCount),
            TotalRefundedCount = items.Sum(x => x.RefundedCount),
            TotalDiscountAmount = items.Sum(x => x.TotalDiscount),
            TotalOrderCount = items.Sum(x => x.OrderCount),
            Items = items
        };

        return OkResult(dto, fromUtc, toUtc, new List<string>(), isPartial: false);
    }

    public async Task<ReportServiceResult<CustomerReportDto>> GetCustomersReportAsync(ReportQueryDto query, CancellationToken ct = default)
    {
        if (!TryResolveUtcRange(query.FromDate, query.ToDate, out var fromUtc, out var toUtc, out var rangeError))
        {
            return FailResult<CustomerReportDto>(400, rangeError!);
        }

        var orderUrl = $"api/orders/stats/customers?fromDate={FormatUtc(fromUtc)}&toDate={FormatUtc(toUtc)}";
        var orderRes = await GetAsync<ApiResponse<OrderCustomerStatsTempDto>>(OrderClientName, orderUrl, ct);
        if (orderRes == null || !orderRes.Success || orderRes.Data == null)
        {
            return FailResult<CustomerReportDto>(503, "Dịch vụ đơn hàng tạm thời không khả dụng. Vui lòng thử lại sau.");
        }

        var buyingCustomers = orderRes.Data.Customers;
        var totalMemberOrders = buyingCustomers.Sum(c => c.OrderCount);
        var totalPaid = buyingCustomers.Sum(c => c.TotalPaid);
        var activeBuyingCount = buyingCustomers.Count;

        var warnings = new List<string>();
        bool isPartial = false;

        var customerIds = buyingCustomers.Select(c => c.CustomerId).Distinct().ToList();
        var (lookupItems, lookupOk) = await FetchCustomersLookupAsync(customerIds, ct);
        var tierStatsRes = await GetAsync<ApiResponse<CustomerTierStatsTempDto>>(CustomerClientName, "api/customers/stats/tiers", ct);

        var lookupMap = lookupItems
            .GroupBy(c => c.Id)
            .ToDictionary(g => g.Key, g => g.First());
        if (!lookupOk || tierStatsRes == null || !tierStatsRes.Success || tierStatsRes.Data == null)
        {
            isPartial = true;
            warnings.Add("Không thể kết nối CustomerService; báo cáo thiếu phân nhóm theo hạng thành viên.");
        }

        var topCustomers = buyingCustomers.Select(c =>
        {
            lookupMap.TryGetValue(c.CustomerId, out var info);
            return new CustomerPurchaseItemDto
            {
                CustomerId = c.CustomerId,
                FullName = info?.FullName ?? $"Khách hàng #{c.CustomerId}",
                Tier = info?.Tier ?? string.Empty,
                OrderCount = c.OrderCount,
                TotalPaid = c.TotalPaid
            };
        }).ToList();

        var tierBreakdown = new List<CustomerTierSummaryDto>();
        if (!isPartial && tierStatsRes?.Data != null)
        {
            var registeredByTier = tierStatsRes.Data.Tiers.ToDictionary(t => t.Tier);
            var standardTiers = new[] { "Thường", "Bạc", "Vàng", "Kim Cương" };
            var allTierNames = standardTiers
                .Concat(registeredByTier.Keys)
                .Concat(topCustomers.Where(c => !string.IsNullOrWhiteSpace(c.Tier)).Select(c => c.Tier))
                .Distinct()
                .ToList();

            foreach (var tierName in allTierNames)
            {
                var inTier = topCustomers.Where(c => c.Tier == tierName).ToList();
                registeredByTier.TryGetValue(tierName, out var reg);

                tierBreakdown.Add(new CustomerTierSummaryDto
                {
                    Tier = tierName,
                    BuyingCustomerCount = inTier.Count,
                    OrderCount = inTier.Sum(x => x.OrderCount),
                    TotalPaid = inTier.Sum(x => x.TotalPaid),
                    TotalRegisteredActive = reg?.ActiveCount ?? 0,
                    TotalRegisteredInactive = reg?.InactiveCount ?? 0
                });
            }
        }

        var dto = new CustomerReportDto
        {
            ActiveBuyingCustomers = activeBuyingCount,
            TotalMemberOrders = totalMemberOrders,
            WalkInOrderCount = orderRes.Data.WalkInOrderCount,
            PurchaseFrequency = activeBuyingCount > 0 ? Math.Round((decimal)totalMemberOrders / activeBuyingCount, 2) : 0m,
            AverageOrderValue = totalMemberOrders > 0 ? Math.Round(totalPaid / totalMemberOrders, 2) : 0m,
            TotalPaid = totalPaid,
            TierBreakdown = tierBreakdown,
            TopCustomers = topCustomers.Take(20).ToList()
        };

        return OkResult(dto, fromUtc, toUtc, warnings, isPartial);
    }

    private async Task<(List<ProductTempDto> Items, bool Success)> FetchProductsByIdsAsync(List<int> productIds, CancellationToken ct)
    {
        if (productIds.Count == 0)
        {
            return (new List<ProductTempDto>(), true);
        }

        var sortedIds = productIds.Distinct().OrderBy(id => id).ToList();
        var cacheKey = $"report:products:by-ids:{string.Join(',', sortedIds)}";

        if (_cache != null && _cache.TryGetValue(cacheKey, out List<ProductTempDto>? cached) && cached != null)
        {
            return (cached, true);
        }

        var all = new List<ProductTempDto>();
        foreach (var batch in sortedIds.Chunk(ProductBatchSize))
        {
            var idsParam = string.Join(',', batch);
            var res = await GetAsync<ApiResponse<List<ProductTempDto>>>(ProductClientName, $"api/products/by-ids?ids={idsParam}", ct);
            if (res == null || !res.Success || res.Data == null)
            {
                return (new List<ProductTempDto>(), false);
            }
            all.AddRange(res.Data);
        }

        _cache?.Set(cacheKey, all, ProductCacheTtl);
        return (all, true);
    }

    private async Task<(List<CustomerLookupTempDto> Items, bool Success)> FetchCustomersLookupAsync(List<int> customerIds, CancellationToken ct)
    {
        if (customerIds.Count == 0)
        {
            return (new List<CustomerLookupTempDto>(), true);
        }

        var all = new List<CustomerLookupTempDto>();
        foreach (var batch in customerIds.Chunk(CustomerLookupBatchSize))
        {
            var res = await PostAsync<object, ApiResponse<List<CustomerLookupTempDto>>>(
                CustomerClientName,
                "api/customers/lookup",
                new { CustomerIds = batch.ToList() },
                ct);

            if (res == null || !res.Success || res.Data == null)
            {
                return (new List<CustomerLookupTempDto>(), false);
            }
            all.AddRange(res.Data);
        }

        return (all, true);
    }

    private async Task<T?> GetAsync<T>(string clientName, string relativeUrl, CancellationToken ct)
    {
        var client = _httpClientFactory.CreateClient(clientName);
        try
        {
            using var response = await client.GetAsync(relativeUrl, ct);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Service {ClientName} trả về {StatusCode} cho URL {Url}", clientName, (int)response.StatusCode, relativeUrl);
                return default;
            }

            return await response.Content.ReadFromJsonAsync<T>(cancellationToken: ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            _logger.LogError(ex, "Lỗi kết nối/timeout khi gọi {ClientName} tại {Url}", clientName, relativeUrl);
            return default;
        }
    }

    private async Task<TRes?> PostAsync<TReq, TRes>(string clientName, string relativeUrl, TReq body, CancellationToken ct)
    {
        var client = _httpClientFactory.CreateClient(clientName);
        try
        {
            using var response = await client.PostAsJsonAsync(relativeUrl, body, ct);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Service {ClientName} trả về {StatusCode} cho POST {Url}", clientName, (int)response.StatusCode, relativeUrl);
                return default;
            }

            return await response.Content.ReadFromJsonAsync<TRes>(cancellationToken: ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            _logger.LogError(ex, "Lỗi kết nối/timeout khi POST {ClientName} tại {Url}", clientName, relativeUrl);
            return default;
        }
    }

    private static bool TryResolveUtcRange(
        DateTime? fromDate,
        DateTime? toDate,
        out DateTime fromUtc,
        out DateTime toUtc,
        out string? error)
    {
        error = null;
        var todayUtc = DateTime.UtcNow.Date;
        toUtc = toDate.HasValue ? EnsureUtc(toDate.Value) : todayUtc;
        fromUtc = fromDate.HasValue ? EnsureUtc(fromDate.Value) : toUtc.Date.AddDays(-29);

        if (fromUtc > toUtc)
        {
            error = "Ngày bắt đầu (FromDate) không được lớn hơn ngày kết thúc (ToDate).";
            return false;
        }

        if ((toUtc.Date - fromUtc.Date).TotalDays > 366)
        {
            error = "Khoảng thời gian báo cáo tối đa là 366 ngày.";
            return false;
        }

        return true;
    }

    private static DateTime EnsureUtc(DateTime dt) => dt.Kind switch
    {
        DateTimeKind.Utc => dt,
        DateTimeKind.Local => dt.ToUniversalTime(),
        _ => DateTime.SpecifyKind(dt, DateTimeKind.Utc)
    };

    private static string FormatUtc(DateTime dt) =>
        Uri.EscapeDataString(dt.ToString("O", CultureInfo.InvariantCulture));

    private static ReportServiceResult<T> OkResult<T>(
        T data,
        DateTime fromUtc,
        DateTime toUtc,
        List<string> warnings,
        bool isPartial) =>
        new(ApiResponse<ReportResult<T>>.Ok(new ReportResult<T>
        {
            Data = data,
            Warnings = warnings,
            IsPartial = isPartial,
            GeneratedAtUtc = DateTime.UtcNow,
            FromDate = fromUtc,
            ToDate = toUtc
        }));

    private static ReportServiceResult<T> FailResult<T>(int statusCode, string message) =>
        new(ApiResponse<ReportResult<T>>.Fail(message), statusCode);

    // DTO nội bộ dùng để deserialize từ các service nguồn
    private sealed class OrderRevenueStatTempDto
    {
        public string Period { get; set; } = string.Empty;
        public int OrderCount { get; set; }
        public decimal GrossAmount { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal Revenue { get; set; }
    }

    private sealed class OrderBestSellingTempDto
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public int QuantitySold { get; set; }
        public decimal Revenue { get; set; }
    }

    private sealed class ProductTempDto
    {
        public int Id { get; set; }
        public int CategoryId { get; set; }
        public string CategoryName { get; set; } = string.Empty;
        public decimal CostPrice { get; set; }
    }

    private sealed class OrderCustomerStatsTempDto
    {
        public int WalkInOrderCount { get; set; }
        public List<OrderCustomerStatItemTempDto> Customers { get; set; } = new();
    }

    private sealed class OrderCustomerStatItemTempDto
    {
        public int CustomerId { get; set; }
        public int OrderCount { get; set; }
        public decimal TotalPaid { get; set; }
    }

    private sealed class CustomerLookupTempDto
    {
        public int Id { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string Tier { get; set; } = string.Empty;
    }

    private sealed class CustomerTierStatsTempDto
    {
        public List<CustomerTierCountTempDto> Tiers { get; set; } = new();
    }

    private sealed class CustomerTierCountTempDto
    {
        public string Tier { get; set; } = string.Empty;
        public int ActiveCount { get; set; }
        public int InactiveCount { get; set; }
    }
}
