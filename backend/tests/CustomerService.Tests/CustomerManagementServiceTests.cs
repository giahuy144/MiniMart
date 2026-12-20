using System.Net;
using System.Net.Http.Json;
using CustomerService.Data;
using CustomerService.DTOs;
using CustomerService.Models;
using CustomerService.Repositories;
using CustomerService.Services;
using CustomerService.Validators;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using MiniMart.Shared.Responses;
using Moq;
using Moq.Protected;
using Xunit;

namespace CustomerService.Tests;

public class CustomerManagementServiceTests
{
    private static CustomerDbContext CreateInMemoryDbContext(string dbName)
    {
        var options = new DbContextOptionsBuilder<CustomerDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;
        return new CustomerDbContext(options);
    }

    [Fact]
    public async Task CreateCustomerAsync_ShouldSucceed_WhenValidAndUnique()
    {
        // Arrange
        await using var context = CreateInMemoryDbContext(nameof(CreateCustomerAsync_ShouldSucceed_WhenValidAndUnique));
        var repo = new CustomerRepository(context);
        var service = new CustomerManagementService(repo);
        var dto = new CreateCustomerDto
        {
            UserId = Guid.NewGuid(),
            FullName = "Nguyễn Văn Test",
            PhoneNumber = "0912345678",
            Email = "test@minimart.vn",
            Address = "Quy Nhơn"
        };

        // Act
        var result = await service.CreateCustomerAsync(dto);

        // Assert
        Assert.Equal(201, result.StatusCode);
        Assert.True(result.Body.Success);
        Assert.NotNull(result.Body.Data);
        Assert.Equal("Thường", result.Body.Data.Tier);
        Assert.Equal(0, result.Body.Data.Points);
    }

    [Fact]
    public async Task CreateCustomerAsync_ShouldFail_WhenUserIdAlreadyLinked()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var mockRepo = new Mock<ICustomerRepository>();
        mockRepo.Setup(r => r.ExistsByPhoneAsync("0911111111", null, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        mockRepo.Setup(r => r.ExistsByUserIdAsync(userId, null, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var service = new CustomerManagementService(mockRepo.Object);
        var dto = new CreateCustomerDto
        {
            UserId = userId,
            FullName = "Khách Trùng UserId",
            PhoneNumber = "0911111111"
        };

        // Act
        var result = await service.CreateCustomerAsync(dto);

        // Assert
        Assert.Equal(409, result.StatusCode);
        Assert.False(result.Body.Success);
        Assert.Contains("liên kết", result.Body.Message);
    }

    [Fact]
    public async Task AddPointsAsync_ShouldAddPointsAndUpgradeTier()
    {
        // Arrange
        await using var context = CreateInMemoryDbContext(nameof(AddPointsAsync_ShouldAddPointsAndUpgradeTier));
        var customer = new Customer
        {
            FullName = "Khách Bạc",
            PhoneNumber = "0922222222",
            Points = 0,
            TotalSpent = 0,
            Tier = "Thường"
        };
        context.Customers.Add(customer);
        await context.SaveChangesAsync();

        var repo = new CustomerRepository(context);
        var service = new CustomerManagementService(repo);

        // Act: chi tiêu 1,200,000 -> 120 điểm, lên hạng Bạc
        var result = await service.AddPointsAsync(customer.Id, new AddPointsRequestDto
        {
            OrderId = "ORD-20261217-001",
            OrderTotal = 1200000m
        });

        // Assert
        Assert.Equal(200, result.StatusCode);
        Assert.True(result.Body.Success);
        Assert.NotNull(result.Body.Data);
        Assert.Equal(120, result.Body.Data.Points);
        Assert.Equal("Bạc", result.Body.Data.Tier);
        Assert.False(result.Body.Data.AlreadyProcessed);
        Assert.Single(context.PointHistories);
    }

    [Fact]
    public async Task RollbackPointsAsync_ShouldDeductEarnedPoints()
    {
        // Arrange
        await using var context = CreateInMemoryDbContext(nameof(RollbackPointsAsync_ShouldDeductEarnedPoints));
        var customer = new Customer
        {
            FullName = "Khách Hoàn Điểm",
            PhoneNumber = "0933333333",
            Points = 50,
            TotalSpent = 500000m,
            Tier = "Thường"
        };
        context.Customers.Add(customer);
        await context.SaveChangesAsync();

        context.PointHistories.Add(new PointHistory
        {
            CustomerId = customer.Id,
            PointsChanged = 50,
            PointsBalanceAfter = 50,
            TransactionType = "Earn",
            ReferenceId = "ORD-CANCEL-01",
            Reason = "Tích điểm"
        });
        await context.SaveChangesAsync();

        var repo = new CustomerRepository(context);
        var service = new CustomerManagementService(repo);

        // Act
        var result = await service.RollbackPointsAsync(customer.Id, new RollbackPointsRequestDto
        {
            OrderId = "ORD-CANCEL-01",
            Reason = "Khách hủy đơn"
        });

        // Assert
        Assert.Equal(200, result.StatusCode);
        Assert.True(result.Body.Success);
        var updated = await context.Customers.FindAsync(customer.Id);
        Assert.NotNull(updated);
        Assert.Equal(0, updated.Points);
        Assert.Equal(0m, updated.TotalSpent);
    }

    [Fact]
    public async Task CreateCustomerValidator_ShouldFail_WhenPhoneInvalid()
    {
        var validator = new CreateCustomerDtoValidator();
        var result = await validator.ValidateAsync(new CreateCustomerDto
        {
            FullName = "Test",
            PhoneNumber = "abc"
        });

        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task CreateCustomerValidator_ShouldPass_WhenPhoneIsNullOrEmpty()
    {
        var validator = new CreateCustomerDtoValidator();
        var result = await validator.ValidateAsync(new CreateCustomerDto
        {
            FullName = "Khách Online",
            PhoneNumber = null
        });

        Assert.True(result.IsValid);
    }

    [Fact]
    public async Task GetOrCreateMeAsync_ShouldAutoCreateProfile_WhenNotExists()
    {
        // Arrange
        await using var context = CreateInMemoryDbContext(nameof(GetOrCreateMeAsync_ShouldAutoCreateProfile_WhenNotExists));
        var service = new CustomerManagementService(new CustomerRepository(context));
        var userId = Guid.NewGuid();

        // Act
        var result = await service.GetOrCreateMeAsync(userId, "Khách Mới", "new@minimart.vn");

        // Assert
        Assert.Equal(200, result.StatusCode);
        Assert.True(result.Body.Success);
        Assert.NotNull(result.Body.Data);
        Assert.Equal(userId, result.Body.Data.UserId);
        Assert.Null(result.Body.Data.PhoneNumber);
        Assert.Equal("Thường", result.Body.Data.Tier);
    }

    [Fact]
    public async Task GetOrCreateMeAsync_ShouldReturn403_WhenCustomerInactive()
    {
        // Arrange
        await using var context = CreateInMemoryDbContext(nameof(GetOrCreateMeAsync_ShouldReturn403_WhenCustomerInactive));
        var userId = Guid.NewGuid();
        context.Customers.Add(new Customer
        {
            UserId = userId,
            FullName = "Khách Bị Khóa",
            PhoneNumber = null,
            IsActive = false
        });
        await context.SaveChangesAsync();

        var service = new CustomerManagementService(new CustomerRepository(context));

        // Act
        var result = await service.GetOrCreateMeAsync(userId, "Khách Bị Khóa", null);

        // Assert
        Assert.Equal(403, result.StatusCode);
        Assert.False(result.Body.Success);
    }

    [Fact]
    public async Task UpdateMeAsync_ShouldPreservePointsAndTier_AndReturn409OnDuplicatePhone()
    {
        // Arrange
        await using var context = CreateInMemoryDbContext(nameof(UpdateMeAsync_ShouldPreservePointsAndTier_AndReturn409OnDuplicatePhone));
        var userId = Guid.NewGuid();
        context.Customers.AddRange(
            new Customer
            {
                UserId = userId,
                FullName = "Khách A",
                PhoneNumber = null,
                Points = 500,
                TotalSpent = 5000000m,
                Tier = "Vàng",
                IsActive = true
            },
            new Customer
            {
                FullName = "Khách B",
                PhoneNumber = "0988888888",
                IsActive = true
            });
        await context.SaveChangesAsync();

        var service = new CustomerManagementService(new CustomerRepository(context));

        // Act 1: Cập nhật trùng SĐT với Khách B -> 409
        var duplicateResult = await service.UpdateMeAsync(userId, new UpdateCustomerDto
        {
            FullName = "Khách A Mới",
            PhoneNumber = "0988888888"
        });
        Assert.Equal(409, duplicateResult.StatusCode);

        // Act 2: Cập nhật SĐT hợp lệ -> giữ nguyên Points, TotalSpent, Tier
        var okResult = await service.UpdateMeAsync(userId, new UpdateCustomerDto
        {
            FullName = "Khách A Mới",
            PhoneNumber = "0977777777",
            Email = "a@minimart.vn",
            Address = "Quy Nhơn"
        });
        Assert.Equal(200, okResult.StatusCode);
        Assert.Equal(500, okResult.Body.Data!.Points);
        Assert.Equal(5000000m, okResult.Body.Data.TotalSpent);
        Assert.Equal("Vàng", okResult.Body.Data.Tier);
    }

    [Fact]
    public async Task UpdateStatusAndGetPaged_ShouldFilterInactiveForCashier_AndSupportSearchById()
    {
        // Arrange
        await using var context = CreateInMemoryDbContext(nameof(UpdateStatusAndGetPaged_ShouldFilterInactiveForCashier_AndSupportSearchById));
        var c1 = new Customer { FullName = "An Vàng", PhoneNumber = "0901111111", Tier = "Vàng", IsActive = true };
        var c2 = new Customer { FullName = "Bình Thường", PhoneNumber = "0902222222", Tier = "Thường", IsActive = true };
        context.Customers.AddRange(c1, c2);
        await context.SaveChangesAsync();

        var service = new CustomerManagementService(new CustomerRepository(context));

        // Act 1: Admin vô hiệu hóa c2 (soft delete)
        var statusRes = await service.UpdateStatusAsync(c2.Id, false);
        Assert.Equal(200, statusRes.StatusCode);
        Assert.False(statusRes.Body.Data!.IsActive);

        // Act 2: Cashier gọi GetCustomers (includeInactive: false) kể cả truyền isActive: false -> chỉ thấy c1
        var cashierList = await service.GetCustomersAsync(null, null, false, 1, 20, includeInactive: false);
        Assert.Single(cashierList.Data!);
        Assert.Equal(c1.Id, cashierList.Data![0].Id);

        // Act 3: Admin lọc isActive: false -> thấy c2; search theo mã KH (Id) -> tìm được c1
        var adminInactive = await service.GetCustomersAsync(null, null, false, 1, 20, includeInactive: true);
        Assert.Single(adminInactive.Data!);
        Assert.Equal(c2.Id, adminInactive.Data![0].Id);

        var searchById = await service.GetCustomersAsync(c1.Id.ToString(), "Vàng", null, 1, 10, includeInactive: true);
        Assert.Equal(1, searchById.TotalItems);
        Assert.Equal(c1.Id, searchById.Data![0].Id);
    }

    [Fact]
    public async Task UpdateCustomerStatusValidator_ShouldFail_WhenIsActiveNull()
    {
        var validator = new UpdateCustomerStatusDtoValidator();
        var result = await validator.ValidateAsync(new UpdateCustomerStatusDto { IsActive = null });
        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task GetOrCreateMeAsync_ShouldRecover_WhenConcurrentInsertThrowsDbUpdateException()
    {
        // Arrange: lần 1 trả null, SaveChanges ném DbUpdateException do trùng UserId, lần 2 trả hồ sơ đã tạo
        var userId = Guid.NewGuid();
        var existing = new Customer { Id = 10, UserId = userId, FullName = "Khách Song Song", IsActive = true };

        var mockRepo = new Mock<ICustomerRepository>();
        mockRepo.SetupSequence(r => r.GetByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Customer?)null)
            .ReturnsAsync(existing);
        mockRepo.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new DbUpdateException("Duplicate UserId"));

        var service = new CustomerManagementService(mockRepo.Object);

        // Act
        var result = await service.GetOrCreateMeAsync(userId, "Khách Song Song", "ss@minimart.vn");

        // Assert
        Assert.Equal(200, result.StatusCode);
        Assert.Equal(10, result.Body.Data!.Id);
        mockRepo.Verify(r => r.ClearTracker(), Times.Once);
    }

    [Fact]
    public async Task AddPointsAsync_ShouldBeIdempotent_WhenCalledTwiceWithSameOrderId()
    {
        await using var context = CreateInMemoryDbContext(nameof(AddPointsAsync_ShouldBeIdempotent_WhenCalledTwiceWithSameOrderId));
        var customer = new Customer { FullName = "Khách Idempotent", Points = 0, TotalSpent = 0, Tier = "Thường" };
        context.Customers.Add(customer);
        await context.SaveChangesAsync();

        var service = new CustomerManagementService(new CustomerRepository(context));
        var req = new AddPointsRequestDto { OrderId = "ORD-IDEM-01", OrderTotal = 200000m };

        var first = await service.AddPointsAsync(customer.Id, req);
        var second = await service.AddPointsAsync(customer.Id, req);

        Assert.False(first.Body.Data!.AlreadyProcessed);
        Assert.True(second.Body.Data!.AlreadyProcessed);
        Assert.Equal(20, second.Body.Data.Points);
        Assert.Equal(200000m, second.Body.Data.TotalSpent);
        Assert.Single(context.PointHistories);
    }

    [Fact]
    public async Task RollbackPointsAsync_ShouldBeIdempotent_KeepTier_ClampTotalSpent_AndWorkWhenInactive()
    {
        await using var context = CreateInMemoryDbContext(nameof(RollbackPointsAsync_ShouldBeIdempotent_KeepTier_ClampTotalSpent_AndWorkWhenInactive));
        var customer = new Customer
        {
            FullName = "Khách Vàng Khóa",
            Points = 10, // ít hơn số điểm đã tích (50) để test kẹp về 0
            TotalSpent = 200000m,
            Tier = "Vàng",
            IsActive = false // khách đã bị vô hiệu hóa nhưng đơn cũ vẫn phải hoàn
        };
        context.Customers.Add(customer);
        await context.SaveChangesAsync();

        context.PointHistories.Add(new PointHistory
        {
            CustomerId = customer.Id,
            PointsChanged = 50,
            PointsBalanceAfter = 50,
            TransactionType = "Earn",
            ReferenceId = "ORD-GOLD-01"
        });
        await context.SaveChangesAsync();

        var service = new CustomerManagementService(new CustomerRepository(context));
        var req = new RollbackPointsRequestDto { OrderId = "ORD-GOLD-01", OrderTotal = 500000m };

        var first = await service.RollbackPointsAsync(customer.Id, req);
        var second = await service.RollbackPointsAsync(customer.Id, req);

        Assert.Equal(200, first.StatusCode);
        Assert.Equal(200, second.StatusCode);

        var updated = await context.Customers.FindAsync(customer.Id);
        Assert.Equal(0, updated!.Points);
        Assert.Equal(0m, updated.TotalSpent); // kẹp về 0, không âm
        Assert.Equal("Vàng", updated.Tier);   // không hạ hạng

        // Chỉ có 1 bản ghi Rollback với số điểm thực tế đã trừ (-10)
        var rollbacks = context.PointHistories.Where(h => h.TransactionType == "Rollback").ToList();
        Assert.Single(rollbacks);
        Assert.Equal(-10, rollbacks[0].PointsChanged);
    }

    [Fact]
    public async Task RedeemPointsAsync_ShouldValidateRules_LeaveRemainder_AndBeIdempotent()
    {
        await using var context = CreateInMemoryDbContext(nameof(RedeemPointsAsync_ShouldValidateRules_LeaveRemainder_AndBeIdempotent));
        var customer = new Customer { FullName = "Khách Đổi Điểm", Points = 50, IsActive = true };
        context.Customers.Add(customer);
        await context.SaveChangesAsync();

        var service = new CustomerManagementService(new CustomerRepository(context));

        // 1. Dưới mức tối thiểu (10)
        var tooLow = await service.RedeemPointsAsync(customer.Id, new RedeemPointsRequestDto { OrderId = "ORD-R1", Points = 5, OrderTotal = 100000m });
        Assert.Equal(400, tooLow.StatusCode);

        // 2. Vượt số dư
        var overBalance = await service.RedeemPointsAsync(customer.Id, new RedeemPointsRequestDto { OrderId = "ORD-R2", Points = 60, OrderTotal = 100000m });
        Assert.Equal(400, overBalance.StatusCode);

        // 3. Vượt giá trị đơn (30 * 1000 = 30,000 > 20,000)
        var overOrder = await service.RedeemPointsAsync(customer.Id, new RedeemPointsRequestDto { OrderId = "ORD-R3", Points = 30, OrderTotal = 20000m });
        Assert.Equal(400, overOrder.StatusCode);

        // 4. Hợp lệ: đổi 30 điểm -> giảm 30,000đ, dư 20 điểm
        var ok = await service.RedeemPointsAsync(customer.Id, new RedeemPointsRequestDto { OrderId = "ORD-R4", Points = 30, OrderTotal = 100000m });
        Assert.Equal(200, ok.StatusCode);
        Assert.Equal(30000m, ok.Body.Data!.DiscountAmount);
        Assert.Equal(20, ok.Body.Data.RemainingPoints);
        Assert.False(ok.Body.Data.AlreadyProcessed);

        // 5. Gọi lặp -> idempotent, vẫn dư 20 điểm
        var replay = await service.RedeemPointsAsync(customer.Id, new RedeemPointsRequestDto { OrderId = "ORD-R4", Points = 30, OrderTotal = 100000m });
        Assert.True(replay.Body.Data!.AlreadyProcessed);
        Assert.Equal(20, replay.Body.Data.RemainingPoints);
    }

    [Fact]
    public async Task RollbackAfterRedeem_ShouldRefundRedeemedPoints()
    {
        await using var context = CreateInMemoryDbContext(nameof(RollbackAfterRedeem_ShouldRefundRedeemedPoints));
        var customer = new Customer { FullName = "Khách Hoàn Đổi", Points = 50, IsActive = true };
        context.Customers.Add(customer);
        await context.SaveChangesAsync();

        var service = new CustomerManagementService(new CustomerRepository(context));
        await service.RedeemPointsAsync(customer.Id, new RedeemPointsRequestDto { OrderId = "ORD-RR-01", Points = 20, OrderTotal = 100000m });

        var rollback = await service.RollbackPointsAsync(customer.Id, new RollbackPointsRequestDto { OrderId = "ORD-RR-01", Reason = "Hủy đơn" });
        Assert.Equal(200, rollback.StatusCode);

        var updated = await context.Customers.FindAsync(customer.Id);
        Assert.Equal(50, updated!.Points);
        Assert.Contains(context.PointHistories, h => h.TransactionType == "RedeemRefund" && h.PointsChanged == 20);
    }

    [Fact]
    public async Task PointsHistory_ShouldPaginate_AndIsolateMeByUserId()
    {
        await using var context = CreateInMemoryDbContext(nameof(PointsHistory_ShouldPaginate_AndIsolateMeByUserId));
        var user1 = Guid.NewGuid();
        var user2 = Guid.NewGuid();
        var c1 = new Customer { UserId = user1, FullName = "User 1", IsActive = true };
        var c2 = new Customer { UserId = user2, FullName = "User 2", IsActive = true };
        context.Customers.AddRange(c1, c2);
        await context.SaveChangesAsync();

        context.PointHistories.AddRange(
            new PointHistory { CustomerId = c1.Id, PointsChanged = 10, PointsBalanceAfter = 10, TransactionType = "Earn", ReferenceId = "O1" },
            new PointHistory { CustomerId = c1.Id, PointsChanged = 20, PointsBalanceAfter = 30, TransactionType = "Earn", ReferenceId = "O2" },
            new PointHistory { CustomerId = c2.Id, PointsChanged = 99, PointsBalanceAfter = 99, TransactionType = "Earn", ReferenceId = "O3" }
        );
        await context.SaveChangesAsync();

        var service = new CustomerManagementService(new CustomerRepository(context));

        var myPage = await service.GetMyPointsHistoryAsync(user1, page: 1, pageSize: 1);
        Assert.Equal(200, myPage.StatusCode);
        Assert.Equal(2, myPage.Body.Data!.TotalItems);
        Assert.Single(myPage.Body.Data.Data!);
        Assert.All(myPage.Body.Data.Data!, h => Assert.Equal(c1.Id, h.CustomerId));

        // User không có hồ sơ -> 404
        var unknown = await service.GetMyPointsHistoryAsync(Guid.NewGuid(), 1, 20);
        Assert.Equal(404, unknown.StatusCode);
    }

    [Fact]
    public async Task RedeemPointsAsync_ShouldFail_WhenInsufficientPoints()
    {
        await using var context = CreateInMemoryDbContext(nameof(RedeemPointsAsync_ShouldFail_WhenInsufficientPoints));
        var customer = new Customer { FullName = "Khách ít điểm", Points = 15, IsActive = true };
        context.Customers.Add(customer);
        await context.SaveChangesAsync();

        var service = new CustomerManagementService(new CustomerRepository(context));
        var result = await service.RedeemPointsAsync(
            customer.Id,
            new RedeemPointsRequestDto { OrderId = "ORD-LOW-PTS", Points = 20, OrderTotal = 100000m });

        Assert.Equal(400, result.StatusCode);
        Assert.False(result.Body.Success);
        Assert.Contains("không đủ", result.Body.Message);
        Assert.Equal(15, (await context.Customers.FindAsync(customer.Id))!.Points);
    }

    [Fact]
    public async Task AddPointsAsync_ShouldBeIdempotent_ForSameReferenceId()
    {
        await using var context = CreateInMemoryDbContext(nameof(AddPointsAsync_ShouldBeIdempotent_ForSameReferenceId));
        var customer = new Customer { FullName = "Khách Idempotent", Points = 0, TotalSpent = 0, IsActive = true };
        context.Customers.Add(customer);
        await context.SaveChangesAsync();

        var service = new CustomerManagementService(new CustomerRepository(context));
        var first = await service.AddPointsAsync(customer.Id, new AddPointsRequestDto { OrderId = "ORD-DUP-01", OrderTotal = 200000m });
        var second = await service.AddPointsAsync(customer.Id, new AddPointsRequestDto { OrderId = "ORD-DUP-01", OrderTotal = 200000m });

        Assert.Equal(200, first.StatusCode);
        Assert.Equal(200, second.StatusCode);
        Assert.True(second.Body.Data?.AlreadyProcessed);
        Assert.Equal(20, (await context.Customers.FindAsync(customer.Id))!.Points);
        Assert.Equal(200000m, (await context.Customers.FindAsync(customer.Id))!.TotalSpent);
        Assert.Single(context.PointHistories, h => h.ReferenceId == "ORD-DUP-01" && h.TransactionType == "Earn");
    }

    [Fact]
    public async Task AddAndRedeem_ShouldReturn409_WhenOrderAlreadyRolledBack()
    {
        await using var context = CreateInMemoryDbContext(nameof(AddAndRedeem_ShouldReturn409_WhenOrderAlreadyRolledBack));
        var customer = new Customer { FullName = "Khách Đã Hủy", Points = 100, IsActive = true };
        context.Customers.Add(customer);
        await context.SaveChangesAsync();

        context.PointHistories.Add(new PointHistory
        {
            CustomerId = customer.Id,
            PointsChanged = 0,
            PointsBalanceAfter = 100,
            TransactionType = "Rollback",
            ReferenceId = "ORD-RB-FIRST"
        });
        await context.SaveChangesAsync();

        var service = new CustomerManagementService(new CustomerRepository(context));

        var addRes = await service.AddPointsAsync(customer.Id, new AddPointsRequestDto { OrderId = "ORD-RB-FIRST", OrderTotal = 100000m });
        var redeemRes = await service.RedeemPointsAsync(customer.Id, new RedeemPointsRequestDto { OrderId = "ORD-RB-FIRST", Points = 10, OrderTotal = 100000m });

        Assert.Equal(409, addRes.StatusCode);
        Assert.Equal(409, redeemRes.StatusCode);
    }

    [Fact]
    public async Task RollbackPointsAsync_ShouldRecordZeroRollback_WhenNoEarnOrRedeemExists()
    {
        await using var context = CreateInMemoryDbContext(nameof(RollbackPointsAsync_ShouldRecordZeroRollback_WhenNoEarnOrRedeemExists));
        var customer = new Customer { FullName = "Khách Chưa Tích", Points = 20 };
        context.Customers.Add(customer);
        await context.SaveChangesAsync();

        var service = new CustomerManagementService(new CustomerRepository(context));
        var first = await service.RollbackPointsAsync(customer.Id, new RollbackPointsRequestDto { OrderId = "ORD-EMPTY-01" });
        var second = await service.RollbackPointsAsync(customer.Id, new RollbackPointsRequestDto { OrderId = "ORD-EMPTY-01" });

        Assert.Equal(200, first.StatusCode);
        Assert.Equal(200, second.StatusCode);
        Assert.Single(context.PointHistories, h => h.ReferenceId == "ORD-EMPTY-01" && h.TransactionType == "Rollback" && h.PointsChanged == 0);
    }

    [Fact]
    public async Task AddPointsAsync_ShouldReturn403_WhenCashierSendsCustomPoints()
    {
        await using var context = CreateInMemoryDbContext(nameof(AddPointsAsync_ShouldReturn403_WhenCashierSendsCustomPoints));
        var customer = new Customer { FullName = "Khách", Points = 0 };
        context.Customers.Add(customer);
        await context.SaveChangesAsync();

        var service = new CustomerManagementService(new CustomerRepository(context));
        var res = await service.AddPointsAsync(
            customer.Id,
            new AddPointsRequestDto { OrderId = "ORD-CUSTOM", OrderTotal = 10000m, CustomPoints = 999 },
            allowCustomPoints: false);

        Assert.Equal(403, res.StatusCode);
    }

    [Fact]
    public async Task RollbackPointsAsync_ShouldBeIdempotent_ForSameReferenceId()
    {
        await using var context = CreateInMemoryDbContext(nameof(RollbackPointsAsync_ShouldBeIdempotent_ForSameReferenceId));
        var customer = new Customer { FullName = "Khách Hoàn Điểm", Points = 0, TotalSpent = 0, IsActive = true };
        context.Customers.Add(customer);
        await context.SaveChangesAsync();

        var service = new CustomerManagementService(new CustomerRepository(context));
        await service.AddPointsAsync(customer.Id, new AddPointsRequestDto { OrderId = "ORD-RB-DUP", OrderTotal = 100000m });
        var rb1 = await service.RollbackPointsAsync(customer.Id, new RollbackPointsRequestDto { OrderId = "ORD-RB-DUP", OrderTotal = 100000m });
        var rb2 = await service.RollbackPointsAsync(customer.Id, new RollbackPointsRequestDto { OrderId = "ORD-RB-DUP", OrderTotal = 100000m });

        Assert.Equal(200, rb1.StatusCode);
        Assert.Equal(200, rb2.StatusCode);
        Assert.Equal(0, (await context.Customers.FindAsync(customer.Id))!.Points);
        Assert.Equal(0m, (await context.Customers.FindAsync(customer.Id))!.TotalSpent);
        Assert.Single(context.PointHistories, h => h.ReferenceId == "ORD-RB-DUP" && h.TransactionType == "Rollback");
    }

    [Fact]
    public async Task AddPointsAsync_ShouldUpdateTier_BasedOnTotalSpent()
    {
        await using var context = CreateInMemoryDbContext(nameof(AddPointsAsync_ShouldUpdateTier_BasedOnTotalSpent));
        var customer = new Customer { FullName = "Khách Hạng", Points = 0, TotalSpent = 0, Tier = "Thường", IsActive = true };
        context.Customers.Add(customer);
        await context.SaveChangesAsync();

        var service = new CustomerManagementService(new CustomerRepository(context));
        await service.AddPointsAsync(customer.Id, new AddPointsRequestDto { OrderId = "O-TIER-1", OrderTotal = 1000000m });
        Assert.Equal("Bạc", (await context.Customers.FindAsync(customer.Id))!.Tier);

        await service.AddPointsAsync(customer.Id, new AddPointsRequestDto { OrderId = "O-TIER-2", OrderTotal = 4000000m });
        Assert.Equal("Vàng", (await context.Customers.FindAsync(customer.Id))!.Tier);

        await service.AddPointsAsync(customer.Id, new AddPointsRequestDto { OrderId = "O-TIER-3", OrderTotal = 5000000m });
        Assert.Equal("Kim Cương", (await context.Customers.FindAsync(customer.Id))!.Tier);
    }

    [Fact]
    public async Task OrderHistoryClient_ShouldReturnOrders_AndReturn503OnTimeout()
    {
        // 1. Thành công
        var handlerMock = new Mock<HttpMessageHandler>();
        var expectedPaged = PagedResponse<CustomerOrderDto>.Create(
            new List<CustomerOrderDto> { new() { OrderNumber = "ORD-1", TotalAmount = 50000m, Status = "Confirmed" } },
            1, 1, 20);

        handlerMock.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(new HttpResponseMessage
            {
                StatusCode = HttpStatusCode.OK,
                Content = JsonContent.Create(expectedPaged)
            });

        var factoryMock = new Mock<IHttpClientFactory>();
        factoryMock.Setup(f => f.CreateClient(OrderHistoryClient.ClientName))
            .Returns(new HttpClient(handlerMock.Object) { BaseAddress = new Uri("http://localhost:5005") });

        var client = new OrderHistoryClient(factoryMock.Object, NullLogger<OrderHistoryClient>.Instance);
        var okRes = await client.GetCustomerOrdersAsync(1, 1, 20);
        Assert.Equal(200, okRes.StatusCode);
        Assert.Single(okRes.Body.Data!.Data!);

        // 2. Timeout -> 503
        var timeoutHandler = new Mock<HttpMessageHandler>();
        timeoutHandler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ThrowsAsync(new TaskCanceledException("Request timed out"));

        factoryMock.Setup(f => f.CreateClient(OrderHistoryClient.ClientName))
            .Returns(new HttpClient(timeoutHandler.Object) { BaseAddress = new Uri("http://localhost:5005") });

        var timeoutRes = await client.GetCustomerOrdersAsync(1, 1, 20);
        Assert.Equal(503, timeoutRes.StatusCode);
        Assert.False(timeoutRes.Body.Success);
    }

    [Fact]
    public async Task GetMyOrdersAsync_ShouldIsolateByUserId_AndReturn403WhenInactive()
    {
        await using var context = CreateInMemoryDbContext(nameof(GetMyOrdersAsync_ShouldIsolateByUserId_AndReturn403WhenInactive));
        var activeUser = Guid.NewGuid();
        var lockedUser = Guid.NewGuid();
        var c1 = new Customer { UserId = activeUser, FullName = "Active", IsActive = true };
        var c2 = new Customer { UserId = lockedUser, FullName = "Locked", IsActive = false };
        context.Customers.AddRange(c1, c2);
        await context.SaveChangesAsync();

        var orderClientMock = new Mock<IOrderHistoryClient>();
        orderClientMock.Setup(x => x.GetCustomerOrdersAsync(c1.Id, 1, 20, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ServiceResult<PagedResponse<CustomerOrderDto>>(
                ApiResponse<PagedResponse<CustomerOrderDto>>.Ok(
                    PagedResponse<CustomerOrderDto>.Create(new List<CustomerOrderDto>(), 0, 1, 20))));

        var service = new CustomerManagementService(new CustomerRepository(context), orderHistoryClient: orderClientMock.Object);

        var ok = await service.GetMyOrdersAsync(activeUser, 1, 20);
        Assert.Equal(200, ok.StatusCode);
        orderClientMock.Verify(x => x.GetCustomerOrdersAsync(c1.Id, 1, 20, It.IsAny<CancellationToken>()), Times.Once);

        var forbidden = await service.GetMyOrdersAsync(lockedUser, 1, 20);
        Assert.Equal(403, forbidden.StatusCode);
    }

    [Fact]
    public async Task TierStatsAndLookup_ShouldReturnCounts_AndRejectOver500Ids()
    {
        await using var context = CreateInMemoryDbContext(nameof(TierStatsAndLookup_ShouldReturnCounts_AndRejectOver500Ids));
        var c1 = new Customer { FullName = "Khách Bạc", Tier = "Bạc", IsActive = true };
        var c2 = new Customer { FullName = "Khách Thường Khóa", Tier = "Thường", IsActive = false };
        context.Customers.AddRange(c1, c2);
        await context.SaveChangesAsync();

        var service = new CustomerManagementService(new CustomerRepository(context));

        var stats = await service.GetTierStatsAsync();
        Assert.Equal(200, stats.StatusCode);
        Assert.Equal(2, stats.Body.Data!.TotalCustomers);
        Assert.Equal(1, stats.Body.Data.ActiveCustomers);
        Assert.Equal(1, stats.Body.Data.InactiveCustomers);

        var lookup = await service.LookupCustomersAsync(new List<int> { c1.Id, c2.Id });
        Assert.Equal(200, lookup.StatusCode);
        Assert.Equal(2, lookup.Body.Data!.Count);

        var over = await service.LookupCustomersAsync(Enumerable.Range(1, 501).ToList());
        Assert.Equal(400, over.StatusCode);
    }
}
