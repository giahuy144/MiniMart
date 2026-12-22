using AuthService.Models;
using Microsoft.EntityFrameworkCore;
using MiniMart.Shared.Constants;

namespace AuthService.Data;

public class AuthDbContext : DbContext
{
    // Pre-computed SHA256("123456") base64 hash so HasData stays static and deterministic
    private const string DefaultSeedPasswordHash = "jZae727K08KaOmKSgOaGzww/XVqGr/PKEgIMkjrcbJI=";

    public AuthDbContext(DbContextOptions<AuthDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Username).IsUnique();
            entity.HasIndex(e => e.Email).IsUnique();
            entity.Property(e => e.Username).HasMaxLength(50).IsRequired();
            entity.Property(e => e.Email).HasMaxLength(254).IsRequired();
            entity.Property(e => e.FullName).HasMaxLength(150).IsRequired();
            entity.Property(e => e.PhoneNumber).HasMaxLength(20);
            entity.Property(e => e.Role).HasMaxLength(30).IsRequired();
        });

        var adminId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var cashierId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var stockId = Guid.Parse("33333333-3333-3333-3333-333333333333");
        var custId = Guid.Parse("44444444-4444-4444-4444-444444444444");
        var promotionManagerId = Guid.Parse("55555555-5555-5555-5555-555555555555");
        var seededAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        modelBuilder.Entity<User>().HasData(
            new User
            {
                Id = adminId,
                Username = "admin",
                FullName = "Quản Trị Viên",
                Email = "admin@gmail.com",
                PhoneNumber = "0900000001",
                PasswordHash = DefaultSeedPasswordHash,
                Role = RoleConstants.Admin,
                IsActive = true,
                CreatedAt = seededAt
            },
            new User
            {
                Id = cashierId,
                Username = "cashier",
                FullName = "Nhân Viên Thu Ngân",
                Email = "cashier@gmail.com",
                PhoneNumber = "0900000002",
                PasswordHash = DefaultSeedPasswordHash,
                Role = RoleConstants.Cashier,
                IsActive = true,
                CreatedAt = seededAt
            },
            new User
            {
                Id = stockId,
                Username = "stockkeeper",
                FullName = "Thủ Kho Hàng",
                Email = "stock@gmail.com",
                PhoneNumber = "0900000003",
                PasswordHash = DefaultSeedPasswordHash,
                Role = RoleConstants.Stockkeeper,
                IsActive = true,
                CreatedAt = seededAt
            },
            new User
            {
                Id = promotionManagerId,
                Username = "promotionmanager",
                FullName = "Quản lý khuyến mãi",
                Email = "promo@gmail.com",
                PhoneNumber = "0900000005",
                PasswordHash = DefaultSeedPasswordHash,
                Role = RoleConstants.PromotionManager,
                IsActive = true,
                CreatedAt = seededAt
            },
            new User
            {
                Id = custId,
                Username = "customer",
                FullName = "Nguyễn Văn Khách",
                Email = "customer@gmail.com",
                PhoneNumber = "0900000004",
                PasswordHash = DefaultSeedPasswordHash,
                Role = RoleConstants.Customer,
                IsActive = true,
                CreatedAt = seededAt
            }
        );
    }
}
