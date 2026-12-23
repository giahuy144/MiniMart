using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using MiniMart.Shared.Responses;
using Moq;
using Moq.Protected;
using ReportService.DTOs;
using ReportService.Services;
using ReportService.Validators;
using Xunit;

namespace ReportService.Tests;

public class ReportAnalyticsServiceTests
{
    private static IHttpClientFactory CreateMockFactory(Func<HttpRequestMessage, HttpResponseMessage> responder)
    {
        var handlerMock = new Mock<HttpMessageHandler>();
        handlerMock.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync((HttpRequestMessage req, CancellationToken _) =>
            {
                var response = responder(req);
                if (response.StatusCode == HttpStatusCode.NotFound &&
                    req.RequestUri?.AbsolutePath.Contains("reports/disposal-loss", StringComparison.OrdinalIgnoreCase) == true)
                {
                    response.Dispose();
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = JsonContent.Create(ApiResponse<object>.Ok(new { TotalLoss = 0m }))
                    };
                }
                return response;
            });

        var factoryMock = new Mock<IHttpClientFactory>();
        factoryMock.Setup(f => f.CreateClient(It.IsAny<string>()))
            .Returns((string name) => new HttpClient(handlerMock.Object)
            {
                BaseAddress = new Uri(name switch
                {
                    ReportAnalyticsService.OrderClientName => "http://localhost:5005",
                    ReportAnalyticsService.InventoryClientName => "http://localhost:5003",
                    ReportAnalyticsService.ProductClientName => "http://localhost:5002",
                    ReportAnalyticsService.PromotionClientName => "http://localhost:5004",
                    ReportAnalyticsService.CustomerClientName => "http://localhost:5006",
                    _ => "http://localhost:5000"
                })
            });

        return factoryMock.Object;
    }

    [Fact]
    public async Task ReportQueryValidator_ShouldRejectInvalidRange_Over366Days_InvalidGroupBy_AndInvalidTop()
    {
        var validator = new ReportQueryDtoValidator();

        Assert.False((await validator.ValidateAsync(new ReportQueryDto
        {
            FromDate = new DateTime(2026, 12, 20, 0, 0, 0, DateTimeKind.Utc),
            ToDate = new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc)
        })).IsValid);

        Assert.False((await validator.ValidateAsync(new ReportQueryDto
        {
            FromDate = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            ToDate = new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Utc)
        })).IsValid);

        Assert.False((await validator.ValidateAsync(new ReportQueryDto { GroupBy = "hour" })).IsValid);
        Assert.False((await validator.ValidateAsync(new ReportQueryDto { Top = 101 })).IsValid);

        Assert.True((await validator.ValidateAsync(new ReportQueryDto
        {
            FromDate = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc),
            ToDate = new DateTime(2026, 12, 17, 0, 0, 0, DateTimeKind.Utc),
            GroupBy = "week",
            Top = 20
        })).IsValid);
    }

    [Fact]
    public async Task GetRevenueReportAsync_ShouldMatchOrderTotalRevenue_AndEstimateProfit()
    {
        var factory = CreateMockFactory(req =>
        {
            var url = req.RequestUri!.ToString();
            if (url.Contains("api/orders/stats/revenue"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(ApiResponse<object>.Ok(new[]
                    {
                        new { Period = "2026-12-16", OrderCount = 2, GrossAmount = 120000m, DiscountAmount = 10000m, Revenue = 110000m },
                        new { Period = "2026-12-17", OrderCount = 1, GrossAmount = 90000m, DiscountAmount = 0m, Revenue = 90000m }
                    }))
                };
            }
            if (url.Contains("api/orders/stats/best-selling"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(ApiResponse<object>.Ok(new[]
                    {
                        new { ProductId = 1, ProductName = "Sữa", QuantitySold = 4, Revenue = 200000m }
                    }))
                };
            }
            if (url.Contains("api/products/by-ids"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(ApiResponse<object>.Ok(new[]
                    {
                        new { Id = 1, CategoryId = 1, CategoryName = "Sữa", CostPrice = 30000m }
                    }))
                };
            }
            if (url.Contains("api/inventory/reports/disposal-loss"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(ApiResponse<object>.Ok(new { TotalLoss = 10000m }))
                };
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var service = new ReportAnalyticsService(factory, NullLogger<ReportAnalyticsService>.Instance);
        var res = await service.GetRevenueReportAsync(new ReportQueryDto());

        Assert.Equal(200, res.StatusCode);
        Assert.Equal(200000m, res.Body.Data!.Data.TotalRevenue); // Khớp tổng revenue từ OrderService
        Assert.Equal(10000m, res.Body.Data.Data.DisposalLossAmount);
        Assert.Equal(70000m, res.Body.Data.Data.EstimatedProfit); // revenue - product cost - disposal loss
        Assert.False(res.Body.Data.IsPartial);
        Assert.Contains(res.Body.Data.Warnings, w => w.Contains("ước tính"));
    }

    [Fact]
    public async Task GetRevenueReportAsync_ShouldReturnPartialWithWarning_WhenProductFails_And503WhenOrderFails()
    {
        // 1. ProductService lỗi -> IsPartial = true
        var productFailFactory = CreateMockFactory(req =>
        {
            var url = req.RequestUri!.ToString();
            if (url.Contains("api/orders/stats/revenue"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(ApiResponse<object>.Ok(new[]
                    {
                        new { Period = "2026-12-17", OrderCount = 1, GrossAmount = 50000m, DiscountAmount = 0m, Revenue = 50000m }
                    }))
                };
            }
            if (url.Contains("api/orders/stats/best-selling"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(ApiResponse<object>.Ok(new[]
                    {
                        new { ProductId = 1, ProductName = "Sữa", QuantitySold = 1, Revenue = 50000m }
                    }))
                };
            }
            return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        });

        var svc1 = new ReportAnalyticsService(productFailFactory, NullLogger<ReportAnalyticsService>.Instance);
        var partial = await svc1.GetRevenueReportAsync(new ReportQueryDto());
        Assert.Equal(200, partial.StatusCode);
        Assert.True(partial.Body.Data!.IsPartial);
        Assert.Null(partial.Body.Data.Data.EstimatedProfit);
        Assert.NotEmpty(partial.Body.Data.Warnings);

        // 2. OrderService lỗi -> 503
        var orderFailFactory = CreateMockFactory(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        var svc2 = new ReportAnalyticsService(orderFailFactory, NullLogger<ReportAnalyticsService>.Instance);
        var fail = await svc2.GetRevenueReportAsync(new ReportQueryDto());
        Assert.Equal(503, fail.StatusCode);
    }

    [Fact]
    public async Task GetRevenueReportAsync_ShouldReturnEmptyZeros_WhenNoDataInPeriod()
    {
        var factory = CreateMockFactory(req =>
        {
            if (req.RequestUri!.AbsolutePath.Contains("reports/disposal-loss", StringComparison.OrdinalIgnoreCase))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(ApiResponse<object>.Ok(new { TotalLoss = 0m }))
                };
            }
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(ApiResponse<object>.Ok(Array.Empty<object>()))
            };
        });

        var service = new ReportAnalyticsService(factory, NullLogger<ReportAnalyticsService>.Instance);
        var res = await service.GetRevenueReportAsync(new ReportQueryDto());

        Assert.Equal(200, res.StatusCode);
        Assert.Equal(0m, res.Body.Data!.Data.TotalRevenue);
        Assert.Empty(res.Body.Data.Data.Items);
    }

    [Fact]
    public async Task GetRevenueReportAsync_ShouldHideEstimatedProfitAndWarn_WhenSoldProductHasZeroCostPrice()
    {
        var factory = CreateMockFactory(req =>
        {
            var url = req.RequestUri!.ToString();
            if (url.Contains("api/orders/stats/revenue"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(ApiResponse<object>.Ok(new[]
                    {
                        new { Period = "2026-12-22", OrderCount = 2, GrossAmount = 100000m, DiscountAmount = 0m, Revenue = 100000m }
                    }))
                };
            }
            if (url.Contains("api/orders/stats/best-selling"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(ApiResponse<object>.Ok(new[]
                    {
                        new { ProductId = 10, ProductName = "Mì WinMart", QuantitySold = 2, Revenue = 100000m }
                    }))
                };
            }
            if (url.Contains("api/products/by-ids"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(ApiResponse<object>.Ok(new[]
                    {
                        new { Id = 10, CategoryId = 2, CategoryName = "Mì", CostPrice = 0m }
                    }))
                };
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var service = new ReportAnalyticsService(factory, NullLogger<ReportAnalyticsService>.Instance);
        var res = await service.GetRevenueReportAsync(new ReportQueryDto());

        Assert.Equal(200, res.StatusCode);
        Assert.Equal(100000m, res.Body.Data!.Data.TotalRevenue);
        Assert.Null(res.Body.Data.Data.EstimatedProfit);
        Assert.True(res.Body.Data.IsPartial);
        Assert.Contains(res.Body.Data.Warnings, w => w.Contains("CostPrice <= 0"));
    }

    [Fact]
    public async Task GetRevenueReportAsync_ShouldHideEstimatedProfitAndWarn_WhenSoldProductHasNegativeCostPrice()
    {
        var factory = CreateMockFactory(req =>
        {
            var url = req.RequestUri!.ToString();
            if (url.Contains("api/orders/stats/revenue"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(ApiResponse<object>.Ok(new[]
                    {
                        new { Period = "2026-12-22", OrderCount = 1, GrossAmount = 50000m, DiscountAmount = 0m, Revenue = 50000m }
                    }))
                };
            }
            if (url.Contains("api/orders/stats/best-selling"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(ApiResponse<object>.Ok(new[]
                    {
                        new { ProductId = 11, ProductName = "SP âm giá vốn", QuantitySold = 1, Revenue = 50000m }
                    }))
                };
            }
            if (url.Contains("api/products/by-ids"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(ApiResponse<object>.Ok(new[]
                    {
                        new { Id = 11, CategoryId = 2, CategoryName = "Mì", CostPrice = -1000m }
                    }))
                };
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var service = new ReportAnalyticsService(factory, NullLogger<ReportAnalyticsService>.Instance);
        var res = await service.GetRevenueReportAsync(new ReportQueryDto());

        Assert.Equal(200, res.StatusCode);
        Assert.Equal(50000m, res.Body.Data!.Data.TotalRevenue);
        Assert.Null(res.Body.Data.Data.EstimatedProfit);
        Assert.True(res.Body.Data.IsPartial);
    }

    [Fact]
    public async Task GetRevenueReportAsync_ShouldCalculateProfitNormally_WhenUnsoldProductHasZeroCostPrice()
    {
        var factory = CreateMockFactory(req =>
        {
            var url = req.RequestUri!.ToString();
            if (url.Contains("api/orders/stats/revenue"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(ApiResponse<object>.Ok(new[]
                    {
                        new { Period = "2026-12-22", OrderCount = 1, GrossAmount = 60000m, DiscountAmount = 0m, Revenue = 60000m }
                    }))
                };
            }
            if (url.Contains("api/orders/stats/best-selling"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(ApiResponse<object>.Ok(new[]
                    {
                        new { ProductId = 1, ProductName = "Sữa đã bán", QuantitySold = 2, Revenue = 60000m }
                    }))
                };
            }
            if (url.Contains("api/products/by-ids"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(ApiResponse<object>.Ok(new[]
                    {
                        new { Id = 1, CategoryId = 1, CategoryName = "Sữa", CostPrice = 20000m },
                        new { Id = 99, CategoryId = 1, CategoryName = "Sữa", CostPrice = 0m } // Không nằm trong best-selling
                    }))
                };
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var service = new ReportAnalyticsService(factory, NullLogger<ReportAnalyticsService>.Instance);
        var res = await service.GetRevenueReportAsync(new ReportQueryDto());

        Assert.Equal(200, res.StatusCode);
        Assert.Equal(60000m, res.Body.Data!.Data.TotalRevenue);
        Assert.Equal(20000m, res.Body.Data.Data.EstimatedProfit); // 60,000 - (2 * 20,000)
        Assert.False(res.Body.Data.IsPartial);
    }

    [Fact]
    public async Task GetBestSellingReportAsync_ShouldBatchByIdsOver200_AndFilterByCategory()
    {
        int byIdsCalls = 0;
        var bestItems = Enumerable.Range(1, 205)
            .Select(i => new { ProductId = i, ProductName = $"SP {i}", QuantitySold = 210 - i, Revenue = (decimal)(210 - i) * 1000 })
            .ToList();

        var factory = CreateMockFactory(req =>
        {
            var url = req.RequestUri!.ToString();
            if (url.Contains("api/orders/stats/best-selling"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(ApiResponse<object>.Ok(bestItems))
                };
            }
            if (url.Contains("api/products/by-ids"))
            {
                byIdsCalls++;
                var idsParam = url.Split("ids=")[1];
                var ids = idsParam.Split(',').Select(int.Parse).ToList();
                var prods = ids.Select(id => new
                {
                    Id = id,
                    CategoryId = id % 2 == 0 ? 2 : 1,
                    CategoryName = id % 2 == 0 ? "Bánh" : "Sữa",
                    CostPrice = 500m
                }).ToList();

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(ApiResponse<object>.Ok(prods))
                };
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var service = new ReportAnalyticsService(factory, NullLogger<ReportAnalyticsService>.Instance);
        var res = await service.GetBestSellingReportAsync(new ReportQueryDto { CategoryId = 2, Top = 10 });

        Assert.Equal(200, res.StatusCode);
        Assert.Equal(2, byIdsCalls); // 205 sản phẩm -> chia thành 2 lô (200 + 5)
        Assert.Equal(10, res.Body.Data!.Data.Items.Count);
        Assert.All(res.Body.Data.Data.Items, x => Assert.Equal(2, x.CategoryId));
    }

    [Fact]
    public async Task GetCustomersReportAsync_ShouldBatchLookupOver500_AndPreserveVietnameseTiers()
    {
        int lookupCalls = 0;
        var custStats = Enumerable.Range(1, 505)
            .Select(i => new { CustomerId = i, OrderCount = 2, TotalPaid = 100000m })
            .ToList();

        var factory = CreateMockFactory(req =>
        {
            var url = req.RequestUri!.ToString();
            if (url.Contains("api/orders/stats/customers"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(ApiResponse<object>.Ok(new { WalkInOrderCount = 3, Customers = custStats }))
                };
            }
            if (url.Contains("api/customers/lookup"))
            {
                lookupCalls++;
                var body = req.Content!.ReadFromJsonAsync<LookupBody>().GetAwaiter().GetResult()!;
                var list = body.CustomerIds
                    .Select(i => new { Id = i, FullName = $"KH {i}", Tier = i <= 5 ? "Kim Cương" : "Thường" })
                    .ToList();
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(ApiResponse<object>.Ok(list))
                };
            }
            if (url.Contains("api/customers/stats/tiers"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(ApiResponse<object>.Ok(new
                    {
                        Tiers = new[]
                        {
                            new { Tier = "Thường", ActiveCount = 500, InactiveCount = 0 },
                            new { Tier = "Bạc", ActiveCount = 0, InactiveCount = 0 },
                            new { Tier = "Vàng", ActiveCount = 0, InactiveCount = 0 },
                            new { Tier = "Kim Cương", ActiveCount = 5, InactiveCount = 1 }
                        }
                    }))
                };
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var service = new ReportAnalyticsService(factory, NullLogger<ReportAnalyticsService>.Instance);
        var res = await service.GetCustomersReportAsync(new ReportQueryDto());

        Assert.Equal(200, res.StatusCode);
        Assert.Equal(2, lookupCalls); // 505 khách -> chia thành 2 lô (500 + 5)
        Assert.Equal(3, res.Body.Data!.Data.WalkInOrderCount);
        Assert.Contains(res.Body.Data.Data.TierBreakdown, t => t.Tier == "Kim Cương" && t.BuyingCustomerCount == 5);
        Assert.Contains(res.Body.Data.Data.TierBreakdown, t => t.Tier == "Thường" && t.BuyingCustomerCount == 500);
    }

    [Fact]
    public async Task GetInventoryAndPromotionsReports_ShouldReturnMappedData()
    {
        var factory = CreateMockFactory(req =>
        {
            var url = req.RequestUri!.ToString();
            if (url.Contains("api/inventory/reports/stock"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(PagedResponse<StockItemReportDto>.Create(
                        new List<StockItemReportDto> { new() { ProductId = 1, ProductName = "Mì", Quantity = 3, MinStockLevel = 10, IsLowStock = true } },
                        1, 1, 20))
                };
            }
            if (url.Contains("api/inventory/reports/transactions"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(PagedResponse<StockTransactionReportDto>.Create(
                        new List<StockTransactionReportDto> { new() { Id = 1, ProductId = 1, TransactionType = "Import", QuantityChange = 10 } },
                        1, 1, 20))
                };
            }
            if (url.Contains("api/promotions/usages/stats"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(ApiResponse<object>.Ok(new[]
                    {
                        new PromotionStatItemDto { PromotionId = 1, Code = "TET", Name = "Tết", UsageCount = 4, RefundedCount = 1, TotalDiscount = 40000m, OrderCount = 4 }
                    }))
                };
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var service = new ReportAnalyticsService(factory, NullLogger<ReportAnalyticsService>.Instance);

        var inv = await service.GetInventoryReportAsync(new ReportQueryDto());
        Assert.Equal(200, inv.StatusCode);
        Assert.Equal(1, inv.Body.Data!.Data.LowStockItemsCount);
        Assert.Single(inv.Body.Data.Data.Transactions);

        var promo = await service.GetPromotionsReportAsync(new ReportQueryDto());
        Assert.Equal(200, promo.StatusCode);
        Assert.Equal(40000m, promo.Body.Data!.Data.TotalDiscountAmount);
    }

    [Fact]
    public async Task GetBestSellingReportAsync_ShouldFilterCategoryBeforeTakingTop_EvenWhenTop20AreOtherCategory()
    {
        // Top 20 đều thuộc CategoryId = 1; sản phẩm 21..25 thuộc CategoryId = 2
        var bestItems = Enumerable.Range(1, 25)
            .Select(i => new { ProductId = i, ProductName = $"SP {i}", QuantitySold = 100 - i, Revenue = (decimal)(100 - i) * 1000 })
            .ToList();

        var factory = CreateMockFactory(req =>
        {
            var url = req.RequestUri!.ToString();
            if (url.Contains("api/orders/stats/best-selling"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(ApiResponse<object>.Ok(bestItems))
                };
            }
            if (url.Contains("api/products/by-ids"))
            {
                var prods = Enumerable.Range(1, 25)
                    .Select(id => new
                    {
                        Id = id,
                        CategoryId = id <= 20 ? 1 : 2,
                        CategoryName = id <= 20 ? "Danh mục A" : "Danh mục B",
                        CostPrice = 500m
                    }).ToList();

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(ApiResponse<object>.Ok(prods))
                };
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var service = new ReportAnalyticsService(factory, NullLogger<ReportAnalyticsService>.Instance);
        var res = await service.GetBestSellingReportAsync(new ReportQueryDto { CategoryId = 2, Top = 5 });

        Assert.Equal(200, res.StatusCode);
        Assert.False(res.Body.Data!.IsPartial);
        Assert.Equal(5, res.Body.Data.Data.Items.Count);
        Assert.All(res.Body.Data.Data.Items, x => Assert.Equal(2, x.CategoryId));
    }

    [Fact]
    public async Task GetRevenueReportAsync_ShouldMarkPartial_WhenBestSellingHits200Limit()
    {
        var best200 = Enumerable.Range(1, 200)
            .Select(i => new { ProductId = i, ProductName = $"SP {i}", QuantitySold = 1, Revenue = 1000m })
            .ToList();

        var factory = CreateMockFactory(req =>
        {
            var url = req.RequestUri!.ToString();
            if (url.Contains("api/orders/stats/revenue"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(ApiResponse<object>.Ok(new[]
                    {
                        new { Period = "2026-12-17", OrderCount = 200, GrossAmount = 200000m, DiscountAmount = 0m, Revenue = 200000m }
                    }))
                };
            }
            if (url.Contains("api/orders/stats/best-selling"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(ApiResponse<object>.Ok(best200))
                };
            }
            if (url.Contains("api/products/by-ids"))
            {
                var prods = Enumerable.Range(1, 200)
                    .Select(id => new { Id = id, CategoryId = 1, CategoryName = "A", CostPrice = 500m })
                    .ToList();
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(ApiResponse<object>.Ok(prods))
                };
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var service = new ReportAnalyticsService(factory, NullLogger<ReportAnalyticsService>.Instance);
        var res = await service.GetRevenueReportAsync(new ReportQueryDto());

        Assert.Equal(200, res.StatusCode);
        Assert.True(res.Body.Data!.IsPartial);
        Assert.Contains(res.Body.Data.Warnings, w => w.Contains("200"));
    }

    [Fact]
    public async Task FetchProductsByIds_ShouldUseMemoryCache_AndRefetchAfterExpiration()
    {
        int productCalls = 0;
        var factory = CreateMockFactory(req =>
        {
            var url = req.RequestUri!.ToString();
            if (url.Contains("api/orders/stats/best-selling"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(ApiResponse<object>.Ok(new[]
                    {
                        new { ProductId = 1, ProductName = "Sữa", QuantitySold = 2, Revenue = 20000m }
                    }))
                };
            }
            if (url.Contains("api/products/by-ids"))
            {
                productCalls++;
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(ApiResponse<object>.Ok(new[]
                    {
                        new { Id = 1, CategoryId = 1, CategoryName = "Sữa", CostPrice = 5000m }
                    }))
                };
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        using var memoryCache = new MemoryCache(new MemoryCacheOptions());
        var service = new ReportAnalyticsService(factory, NullLogger<ReportAnalyticsService>.Instance, memoryCache);

        // Lần 1: gọi ProductService -> productCalls = 1
        await service.GetBestSellingReportAsync(new ReportQueryDto());
        // Lần 2: cache hit -> productCalls vẫn = 1
        await service.GetBestSellingReportAsync(new ReportQueryDto());
        Assert.Equal(1, productCalls);

        // Xóa cache mô phỏng hết TTL 60s -> gọi lại ProductService (productCalls = 2)
        memoryCache.Remove("report:products:by-ids:1");
        await service.GetBestSellingReportAsync(new ReportQueryDto());
        Assert.Equal(2, productCalls);
    }

    private sealed class LookupBody
    {
        public List<int> CustomerIds { get; set; } = new();
    }
}
