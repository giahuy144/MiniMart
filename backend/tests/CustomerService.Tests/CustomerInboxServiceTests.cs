/*
 * Bộ kiểm thử đơn vị cho CustomerInboxService:
 * - Đảm bảo khách A không thể đọc hoặc đánh dấu đã đọc thư của khách B.
 * - Kiểm tra gửi thư theo Customer / Tier / All (bỏ qua khách UserId == null).
 * - Kiểm tra phân trang mới nhất trước, đếm số thư chưa đọc, đọc 1 thư và đọc tất cả.
 */
using CustomerService.Data;
using CustomerService.DTOs;
using CustomerService.Models;
using CustomerService.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CustomerService.Tests;

public sealed class CustomerInboxServiceTests
{
    private static CustomerDbContext CreateInMemoryContext()
    {
        var options = new DbContextOptionsBuilder<CustomerDbContext>()
            .UseInMemoryDatabase($"CustomerInboxTests_{Guid.NewGuid()}")
            .Options;
        return new CustomerDbContext(options);
    }

    [Fact]
    public async Task CustomerA_CannotReadOrMarkAsRead_CustomerB_Message()
    {
        await using var db = CreateInMemoryContext();
        var userA = Guid.NewGuid();
        var userB = Guid.NewGuid();

        db.Customers.AddRange(
            new Customer { Id = 1, UserId = userA, FullName = "Khách A", Email = "a@test.com", Tier = "Thường", IsActive = true },
            new Customer { Id = 2, UserId = userB, FullName = "Khách B", Email = "b@test.com", Tier = "Vàng", IsActive = true }
        );
        db.CustomerInboxMessages.Add(new CustomerInboxMessage
        {
            Id = 10,
            CustomerId = 2,
            Type = "Promotion",
            Title = "Ưu đãi riêng cho B",
            Content = "Mã giảm 20%",
            PromoCode = "VIP20",
            IsRead = false,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();

        var service = new CustomerInboxService(db);

        var readByA = await service.GetMessageByIdAsync(userA, 10);
        var markByA = await service.MarkAsReadAsync(userA, 10);
        var readByB = await service.GetMessageByIdAsync(userB, 10);

        Assert.Null(readByA);
        Assert.False(markByA);
        Assert.NotNull(readByB);
        Assert.Equal("Ưu đãi riêng cho B", readByB.Title);
    }

    [Fact]
    public async Task SendAsync_All_SkipsGuestCustomersWithoutUserId()
    {
        await using var db = CreateInMemoryContext();
        db.Customers.AddRange(
            new Customer { Id = 1, UserId = Guid.NewGuid(), FullName = "Có tài khoản 1", Email = "c1@test.com", IsActive = true },
            new Customer { Id = 2, UserId = null, FullName = "Khách vãng lai", Email = "guest@test.com", IsActive = true },
            new Customer { Id = 3, UserId = Guid.NewGuid(), FullName = "Bị khóa", Email = "locked@test.com", IsActive = false }
        );
        await db.SaveChangesAsync();

        var service = new CustomerInboxService(db);
        var sentCount = await service.SendAsync(new SendInboxMessageRequestDto
        {
            TargetType = "All",
            Type = "General",
            Title = "Thông báo bảo trì",
            Content = "Hệ thống bảo trì lúc 23h."
        });

        Assert.Equal(1, sentCount);
        var messages = await db.CustomerInboxMessages.ToListAsync();
        Assert.Single(messages);
        Assert.Equal(1, messages[0].CustomerId);
    }

    [Fact]
    public async Task SendAsync_Tier_SendsOnlyToMatchingTierWithUserId()
    {
        await using var db = CreateInMemoryContext();
        db.Customers.AddRange(
            new Customer { Id = 1, UserId = Guid.NewGuid(), FullName = "Vàng 1", Email = "v1@test.com", Tier = "Vàng", IsActive = true },
            new Customer { Id = 2, UserId = Guid.NewGuid(), FullName = "Bạc 1", Email = "b1@test.com", Tier = "Bạc", IsActive = true },
            new Customer { Id = 3, UserId = null, FullName = "Vàng vãng lai", Email = "v2@test.com", Tier = "Vàng", IsActive = true }
        );
        await db.SaveChangesAsync();

        var service = new CustomerInboxService(db);
        var sentCount = await service.SendAsync(new SendInboxMessageRequestDto
        {
            TargetType = "Tier",
            Tier = "Vàng",
            Type = "Promotion",
            Title = "Ưu đãi hạng Vàng",
            Content = "Tặng mã GOLD10",
            PromoCode = "GOLD10"
        });

        Assert.Equal(1, sentCount);
    }

    [Fact]
    public async Task Inbox_Pagination_UnreadCount_And_MarkRead_WorkCorrectly()
    {
        await using var db = CreateInMemoryContext();
        var userId = Guid.NewGuid();
        db.Customers.Add(new Customer { Id = 1, UserId = userId, FullName = "Khách A", Email = "a@test.com", IsActive = true });

        var baseTime = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        db.CustomerInboxMessages.AddRange(
            new CustomerInboxMessage { Id = 1, CustomerId = 1, Type = "General", Title = "Thư 1", Content = "ND 1", IsRead = false, CreatedAt = baseTime },
            new CustomerInboxMessage { Id = 2, CustomerId = 1, Type = "Discount", Title = "Thư 2", Content = "ND 2", ReferenceId = "101", IsRead = false, CreatedAt = baseTime.AddMinutes(1) },
            new CustomerInboxMessage { Id = 3, CustomerId = 1, Type = "Promotion", Title = "Thư 3", Content = "ND 3", PromoCode = "SALE", IsRead = false, CreatedAt = baseTime.AddMinutes(2) }
        );
        await db.SaveChangesAsync();

        var service = new CustomerInboxService(db);

        var page1 = await service.GetInboxAsync(userId, page: 1, pageSize: 2);
        Assert.NotNull(page1);
        Assert.Equal(3, page1.TotalCount);
        Assert.Equal(3, page1.UnreadCount);
        Assert.Equal(2, page1.Items.Count);
        Assert.Equal("Thư 3", page1.Items[0].Title);
        Assert.Equal("Thư 2", page1.Items[1].Title);

        var marked = await service.MarkAsReadAsync(userId, 3);
        Assert.True(marked);
        Assert.Equal(2, await service.GetUnreadCountAsync(userId));

        var markedAll = await service.MarkAllAsReadAsync(userId);
        Assert.Equal(2, markedAll);
        Assert.Equal(0, await service.GetUnreadCountAsync(userId));
    }
}
