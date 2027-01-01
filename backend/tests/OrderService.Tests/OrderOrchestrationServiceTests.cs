using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using MiniMart.Shared.Responses;
using Moq;
using Moq.Protected;
using OrderService.Controllers;
using OrderService.Data;
using OrderService.DTOs;
using OrderService.Models;
using OrderService.Services;
using Xunit;

namespace OrderService.Tests;

public class OrderOrchestrationServiceTests
{
    private static OrderDbContext CreateDbContext(string dbName)
    {
        var options = new DbContextOptionsBuilder<OrderDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;
        return new OrderDbContext(options);
    }

    private static IConfiguration CreateConfig() =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Services:ProductServiceUrl"] = "http://localhost:5002",
                ["Services:InventoryServiceUrl"] = "http://localhost:5003",
                ["Services:PromotionServiceUrl"] = "http://localhost:5004",
                ["Services:CustomerServiceUrl"] = "http://localhost:5006",
                ["InternalApi:Key"] = "test-internal-key"
            })
            .Build();

    [Fact]
    public async Task ProcessOrderCheckoutAsync_ShouldFailEarly_WhenCustomerIsInactive_WithoutCallingInventory()
    {
        await using var context = CreateDbContext(nameof(ProcessOrderCheckoutAsync_ShouldFailEarly_WhenCustomerIsInactive_WithoutCallingInventory));
        var calledUrls = new List<string>();

        var handlerMock = new Mock<HttpMessageHandler>();
        handlerMock.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync((HttpRequestMessage req, CancellationToken _) =>
            {
                var url = req.RequestUri!.ToString();
                calledUrls.Add(url);

                if (url.Contains("/api/customers/1"))
                {
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = JsonContent.Create(ApiResponse<CustomerTempDto>.Ok(new CustomerTempDto { Id = 1, IsActive = false }))
                    };
                }

                return new HttpResponseMessage(HttpStatusCode.NotFound);
            });

        var factoryMock = new Mock<IHttpClientFactory>();
        factoryMock.Setup(f => f.CreateClient(It.IsAny<string>()))
            .Returns(() => new HttpClient(handlerMock.Object));

        var service = new OrderOrchestrationService(context, factoryMock.Object, CreateConfig(), NullLogger<OrderOrchestrationService>.Instance);

        var result = await service.ProcessOrderCheckoutAsync(new CreateOrderRequestDto
        {
            CustomerId = 1,
            Items = new List<CreateOrderItemDto> { new() { ProductId = 1, Quantity = 1 } }
        }, "cashier");

        Assert.False(result.Success);
        Assert.Contains("vô hiệu hóa", result.Message);
        Assert.DoesNotContain(calledUrls, u => u.Contains("/api/inventory/deduct"));
    }

    [Fact]
    public async Task ProcessOrderCheckoutAsync_ShouldFailEarly_WhenCustomerServiceUnreachable()
    {
        await using var context = CreateDbContext(nameof(ProcessOrderCheckoutAsync_ShouldFailEarly_WhenCustomerServiceUnreachable));
        var calledUrls = new List<string>();

        var handlerMock = new Mock<HttpMessageHandler>();
        handlerMock.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("Connection refused"));

        var factoryMock = new Mock<IHttpClientFactory>();
        factoryMock.Setup(f => f.CreateClient(It.IsAny<string>()))
            .Returns(() => new HttpClient(handlerMock.Object));

        var service = new OrderOrchestrationService(context, factoryMock.Object, CreateConfig(), NullLogger<OrderOrchestrationService>.Instance);

        var result = await service.ProcessOrderCheckoutAsync(new CreateOrderRequestDto
        {
            CustomerId = 1,
            Items = new List<CreateOrderItemDto> { new() { ProductId = 1, Quantity = 1 } }
        }, "cashier");

        Assert.False(result.Success);
        Assert.Contains("Customer Service", result.Message);
        Assert.Empty(context.Orders);
    }

    [Fact]
    public async Task ProcessOrderCheckoutAsync_ShouldRollbackRedeemedPoints_WhenInventoryDeductFails()
    {
        await using var context = CreateDbContext(nameof(ProcessOrderCheckoutAsync_ShouldRollbackRedeemedPoints_WhenInventoryDeductFails));
        var calledUrls = new List<string>();

        var handlerMock = new Mock<HttpMessageHandler>();
        handlerMock.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync((HttpRequestMessage req, CancellationToken _) =>
            {
                var url = req.RequestUri!.ToString();
                calledUrls.Add(url);

                if (url.Contains("/api/customers/1/points/redeem"))
                {
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = JsonContent.Create(ApiResponse<RedeemPointsTempDto>.Ok(new RedeemPointsTempDto { DiscountAmount = 10000m }))
                    };
                }

                if (url.Contains("/api/customers/1/points/rollback"))
                {
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = JsonContent.Create(ApiResponse<bool>.Ok(true))
                    };
                }

                if (url.Contains("/api/customers/1"))
                {
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = JsonContent.Create(ApiResponse<CustomerTempDto>.Ok(new CustomerTempDto { Id = 1, IsActive = true }))
                    };
                }

                if (url.Contains("/api/products/1"))
                {
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = JsonContent.Create(ApiResponse<ProductTempDto>.Ok(new ProductTempDto
                        {
                            Id = 1,
                            Barcode = "893001",
                            Name = "Sữa tươi",
                            SellingPrice = 50000m,
                            Status = "Active"
                        }))
                    };
                }

                if (url.Contains("/api/inventory/deduct"))
                {
                    return new HttpResponseMessage(HttpStatusCode.BadRequest)
                    {
                        Content = JsonContent.Create(ApiResponse<bool>.Fail("Hết hàng"))
                    };
                }

                return new HttpResponseMessage(HttpStatusCode.OK);
            });

        var factoryMock = new Mock<IHttpClientFactory>();
        factoryMock.Setup(f => f.CreateClient(It.IsAny<string>()))
            .Returns(() => new HttpClient(handlerMock.Object));

        var service = new OrderOrchestrationService(context, factoryMock.Object, CreateConfig(), NullLogger<OrderOrchestrationService>.Instance);

        var result = await service.ProcessOrderCheckoutAsync(new CreateOrderRequestDto
        {
            CustomerId = 1,
            RedeemPoints = 10,
            Items = new List<CreateOrderItemDto> { new() { ProductId = 1, Quantity = 2 } }
        }, "cashier");

        Assert.False(result.Success);
        Assert.Contains(calledUrls, u => u.Contains("/api/inventory/deduct"));
        Assert.DoesNotContain(calledUrls, u => u.Contains("/api/customers/1/points/redeem"));
        Assert.DoesNotContain(calledUrls, u => u.Contains("/api/customers/1/points/rollback"));
    }

    private sealed class ThrowingOnceOrderDbContext : OrderDbContext
    {
        private bool _hasThrown;

        public ThrowingOnceOrderDbContext(DbContextOptions<OrderDbContext> options) : base(options) { }

        public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            if (!_hasThrown)
            {
                _hasThrown = true;
                throw new InvalidOperationException("Simulated DB failure after redeeming points");
            }
            return base.SaveChangesAsync(cancellationToken);
        }
    }

    [Fact]
    public async Task ProcessOrderCheckoutAsync_ShouldRollbackPointsAndInventory_WhenSaveFailsAfterRedeem()
    {
        var dbOptions = new DbContextOptionsBuilder<OrderDbContext>()
            .UseInMemoryDatabase(nameof(ProcessOrderCheckoutAsync_ShouldRollbackPointsAndInventory_WhenSaveFailsAfterRedeem))
            .Options;
        await using var context = new ThrowingOnceOrderDbContext(dbOptions);
        var calledUrls = new List<string>();
        string? redeemOrderId = null;
        int? redeemPoints = null;
        string? rollbackPointsOrderId = null;
        string? rollbackInventoryOrderId = null;
        int? rollbackInventoryQty = null;

        var handlerMock = new Mock<HttpMessageHandler>();
        handlerMock.Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync((HttpRequestMessage req, CancellationToken _) =>
            {
                var url = req.RequestUri!.ToString();
                calledUrls.Add(url);

                if (url.Contains("/api/customers/1/points/redeem"))
                {
                    var body = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
                    using var doc = System.Text.Json.JsonDocument.Parse(body);
                    redeemOrderId = doc.RootElement.GetProperty("orderId").GetString();
                    redeemPoints = doc.RootElement.GetProperty("points").GetInt32();
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = JsonContent.Create(ApiResponse<RedeemPointsTempDto>.Ok(new RedeemPointsTempDto { DiscountAmount = 10000m }))
                    };
                }

                if (url.Contains("/api/customers/1/points/rollback"))
                {
                    var body = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
                    using var doc = System.Text.Json.JsonDocument.Parse(body);
                    rollbackPointsOrderId = doc.RootElement.GetProperty("orderId").GetString();
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = JsonContent.Create(ApiResponse<bool>.Ok(true))
                    };
                }

                if (url.Contains("/api/customers/1"))
                {
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = JsonContent.Create(ApiResponse<CustomerTempDto>.Ok(new CustomerTempDto { Id = 1, IsActive = true }))
                    };
                }

                if (url.Contains("/api/products/1"))
                {
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = JsonContent.Create(ApiResponse<ProductTempDto>.Ok(new ProductTempDto
                        {
                            Id = 1,
                            Barcode = "893001",
                            Name = "Sữa tươi",
                            SellingPrice = 50000m,
                            Status = "Active"
                        }))
                    };
                }

                if (url.Contains("/api/inventory/deduct"))
                {
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = JsonContent.Create(new
                        {
                            success = true,
                            data = new
                            {
                                allocations = new[]
                                {
                                    new { productId = 1, quantity = 2, appliedDiscountPercent = 0 }
                                }
                            }
                        })
                    };
                }

                if (url.Contains("/api/inventory/rollback"))
                {
                    var body = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
                    using var doc = System.Text.Json.JsonDocument.Parse(body);
                    rollbackInventoryOrderId = doc.RootElement.GetProperty("orderId").GetString();
                    rollbackInventoryQty = doc.RootElement.GetProperty("items")[0].GetProperty("quantity").GetInt32();
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = JsonContent.Create(ApiResponse<bool>.Ok(true))
                    };
                }

                if (url.Contains("/api/promotions"))
                {
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = JsonContent.Create(new { success = true, data = Array.Empty<object>() })
                    };
                }

                return new HttpResponseMessage(HttpStatusCode.OK);
            });

        var factoryMock = new Mock<IHttpClientFactory>();
        factoryMock.Setup(f => f.CreateClient(It.IsAny<string>()))
            .Returns(() => new HttpClient(handlerMock.Object));

        var service = new OrderOrchestrationService(context, factoryMock.Object, CreateConfig(), NullLogger<OrderOrchestrationService>.Instance);

        var result = await service.ProcessOrderCheckoutAsync(new CreateOrderRequestDto
        {
            CustomerId = 1,
            RedeemPoints = 10,
            Items = new List<CreateOrderItemDto> { new() { ProductId = 1, Quantity = 2 } }
        }, "cashier");

        Assert.False(result.Success);
        Assert.Contains(calledUrls, u => u.Contains("/api/customers/1/points/redeem"));
        Assert.Equal(10, redeemPoints);
        Assert.Contains(calledUrls, u => u.Contains("/api/customers/1/points/rollback"));
        Assert.Equal(redeemOrderId, rollbackPointsOrderId);
        Assert.Contains(calledUrls, u => u.Contains("/api/inventory/rollback"));
        Assert.Equal(redeemOrderId, rollbackInventoryOrderId);
        Assert.Equal(2, rollbackInventoryQty);
    }

    [Fact]
    public async Task CancelOrderAsync_ShouldCallCustomerRollbackWithInternalKey_OrderNumber_AndOrderTotal()
    {
        await using var context = CreateDbContext(nameof(CancelOrderAsync_ShouldCallCustomerRollbackWithInternalKey_OrderNumber_AndOrderTotal));
        var orderId = Guid.NewGuid();
        context.Orders.Add(new Order
        {
            Id = orderId,
            OrderNumber = "ORD-CANCEL-1",
            CustomerId = 1,
            Status = "Confirmed",
            PaymentStatus = "Paid",
            TotalAmount = 95000m
        });
        await context.SaveChangesAsync();

        bool rollbackCalledWithKey = false;
        string? sentBody = null;
        var handlerMock = new Mock<HttpMessageHandler>();
        handlerMock.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync((HttpRequestMessage req, CancellationToken _) =>
            {
                if (req.RequestUri!.ToString().Contains("/api/customers/1/points/rollback"))
                {
                    if (req.Headers.TryGetValues("X-Internal-Key", out var vals) && vals.Contains("test-internal-key"))
                    {
                        rollbackCalledWithKey = true;
                    }
                    sentBody = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
                }

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(ApiResponse<bool>.Ok(true))
                };
            });

        var factoryMock = new Mock<IHttpClientFactory>();
        factoryMock.Setup(f => f.CreateClient(It.IsAny<string>()))
            .Returns(() => new HttpClient(handlerMock.Object));

        var service = new OrderOrchestrationService(context, factoryMock.Object, CreateConfig(), NullLogger<OrderOrchestrationService>.Instance);

        var res = await service.CancelOrderAsync(orderId, "Khách đổi ý");

        Assert.True(res.Success);
        Assert.True(rollbackCalledWithKey);
        Assert.NotNull(sentBody);
        using var doc = JsonDocument.Parse(sentBody!);
        Assert.Equal("ORD-CANCEL-1", doc.RootElement.GetProperty("orderId").GetString());
        Assert.Equal(95000m, doc.RootElement.GetProperty("orderTotal").GetDecimal());
    }

    [Fact]
    public async Task OrderStats_ShouldExcludeCancelledAndFailed_GroupByWeekAndMonth_AndValidateDates()
    {
        await using var context = CreateDbContext(nameof(OrderStats_ShouldExcludeCancelledAndFailed_GroupByWeekAndMonth_AndValidateDates));
        context.Orders.AddRange(
            new Order
            {
                OrderNumber = "O1",
                CustomerId = 1,
                SubTotal = 100000m,
                DiscountAmount = 10000m,
                TotalAmount = 90000m,
                Status = "Confirmed",
                PaymentStatus = "Paid",
                CreatedAt = new DateTime(2026, 12, 14, 23, 0, 0, DateTimeKind.Utc), // ISO Week 51
                Details = new List<OrderDetail> { new() { ProductId = 1, ProductName = "Sữa", UnitPrice = 50000m, Quantity = 2 } }
            },
            new Order
            {
                OrderNumber = "O2",
                CustomerId = null, // vãng lai
                SubTotal = 50000m,
                DiscountAmount = 0m,
                TotalAmount = 50000m,
                Status = "Completed",
                PaymentStatus = "Paid",
                CreatedAt = new DateTime(2026, 12, 15, 10, 0, 0, DateTimeKind.Utc), // ISO Week 51
                Details = new List<OrderDetail> { new() { ProductId = 1, ProductName = "Sữa", UnitPrice = 50000m, Quantity = 1 } }
            },
            new Order
            {
                OrderNumber = "O3-CANCEL",
                CustomerId = 1,
                SubTotal = 999000m,
                TotalAmount = 999000m,
                Status = "Cancelled",
                PaymentStatus = "Paid",
                CreatedAt = new DateTime(2026, 12, 15, 11, 0, 0, DateTimeKind.Utc)
            },
            new Order
            {
                OrderNumber = "O4-FAIL",
                CustomerId = 2,
                SubTotal = 500000m,
                TotalAmount = 500000m,
                Status = "Failed",
                PaymentStatus = "Unpaid",
                CreatedAt = new DateTime(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc)
            }
        );
        await context.SaveChangesAsync();

        var controller = new OrdersController(
            context,
            Mock.Of<IOrderOrchestrationService>(),
            Mock.Of<IHttpClientFactory>(),
            CreateConfig())
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext
                {
                    User = new System.Security.Claims.ClaimsPrincipal(
                        new System.Security.Claims.ClaimsIdentity(
                            new[] { new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Role, MiniMart.Shared.Constants.RoleConstants.Admin) },
                            "TestAuth"))
                }
            }
        };

        // 1. fromDate > toDate -> 400
        var bad = await controller.GetRevenueStats(
            new DateTime(2026, 12, 16, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 12, 14, 0, 0, 0, DateTimeKind.Utc));
        Assert.IsType<BadRequestObjectResult>(bad.Result);

        // 2. toDate inclusive (2026-12-14 00:00:00 bao gồm cả 23:00 cùng ngày)
        var day14 = await controller.GetRevenueStats(
            new DateTime(2026, 12, 14, 0, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 12, 14, 0, 0, 0, DateTimeKind.Utc),
            "day");
        var day14Res = Assert.IsType<ApiResponse<List<RevenueBreakdownStatDto>>>(Assert.IsType<OkObjectResult>(day14.Result).Value);
        Assert.Single(day14Res.Data!);
        Assert.Equal(90000m, day14Res.Data![0].Revenue);

        // 3. groupBy=week & month -> loại Cancelled/Failed
        var weekRes = await controller.GetRevenueStats(groupBy: "week");
        var weekData = Assert.IsType<ApiResponse<List<RevenueBreakdownStatDto>>>(Assert.IsType<OkObjectResult>(weekRes.Result).Value).Data!;
        Assert.Single(weekData);
        Assert.Equal("2026-W51", weekData[0].Period);
        Assert.Equal(2, weekData[0].OrderCount);
        Assert.Equal(140000m, weekData[0].Revenue);

        var monthRes = await controller.GetRevenueStats(groupBy: "month");
        var monthData = Assert.IsType<ApiResponse<List<RevenueBreakdownStatDto>>>(Assert.IsType<OkObjectResult>(monthRes.Result).Value).Data!;
        Assert.Equal("2026-12", monthData[0].Period);

        // 4. Best-selling & Customer stats
        var best = await controller.GetBestSellingStats();
        var bestData = Assert.IsType<ApiResponse<List<BestSellingStatDto>>>(Assert.IsType<OkObjectResult>(best.Result).Value).Data!;
        Assert.Single(bestData);
        Assert.Equal(3, bestData[0].QuantitySold);
        Assert.Null(bestData[0].CostAmount);

        var custStats = await controller.GetCustomerStats();
        var custData = Assert.IsType<ApiResponse<CustomerOrderStatsResponseDto>>(Assert.IsType<OkObjectResult>(custStats.Result).Value).Data!;
        Assert.Equal(1, custData.WalkInOrderCount);
        Assert.Single(custData.Customers);
        Assert.Equal(90000m, custData.Customers[0].TotalPaid);
    }
}
