using CustomerService.Models;
using Microsoft.EntityFrameworkCore;

namespace CustomerService.Data;

public class CustomerDbContext : DbContext
{
    public CustomerDbContext(DbContextOptions<CustomerDbContext> options) : base(options) { }

    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<PointHistory> PointHistories => Set<PointHistory>();
    public DbSet<CustomerNotification> CustomerNotifications => Set<CustomerNotification>();
    public DbSet<CustomerInboxMessage> CustomerInboxMessages => Set<CustomerInboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Customer>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.PhoneNumber).IsUnique();
            // Đảm bảo mỗi UserId chỉ liên kết tối đa 1 hồ sơ Customer;
            // MySQL cho phép nhiều giá trị NULL trên Unique Index (khách vãng lai).
            entity.HasIndex(e => e.UserId).IsUnique();
            entity.Property(e => e.FullName).HasMaxLength(150).IsRequired();
            // PhoneNumber cho phép NULL để khách đăng ký online chưa có SĐT không đụng Unique Index
            entity.Property(e => e.PhoneNumber).HasMaxLength(20);
            entity.Property(e => e.Tier).HasMaxLength(30).IsRequired();
            entity.Property(e => e.TotalSpent).HasPrecision(18, 2);
        });

        modelBuilder.Entity<PointHistory>(entity =>
        {
            entity.HasKey(e => e.Id);
            // Đảm bảo idempotent ở tầng DB: mỗi (CustomerId, ReferenceId, TransactionType) chỉ tồn tại tối đa 1 lần
            entity.HasIndex(e => new { e.CustomerId, e.ReferenceId, e.TransactionType }).IsUnique();
            entity.Property(e => e.TransactionType).HasMaxLength(30).IsRequired();
            entity.Property(e => e.ReferenceId).HasMaxLength(50);
        });

        modelBuilder.Entity<CustomerNotification>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.CustomerId, e.BatchId }).IsUnique();
            entity.HasIndex(e => new { e.CustomerId, e.CreatedAt });
            entity.Property(e => e.BatchCode).HasMaxLength(80).IsRequired();
            entity.Property(e => e.ExpiryDate).HasColumnType("datetime(6)");
            entity.Property(e => e.DiscountPercent).HasPrecision(5, 2);
            entity.Property(e => e.Title).HasMaxLength(200).IsRequired();
            entity.Property(e => e.Message).HasMaxLength(1000).IsRequired();
            entity.Property(e => e.CreatedAt).HasColumnType("datetime(6)");
        });

        modelBuilder.Entity<CustomerInboxMessage>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.CustomerId, e.CreatedAt });
            entity.HasIndex(e => new { e.CustomerId, e.IsRead });
            entity.Property(e => e.Type).HasMaxLength(30).IsRequired();
            entity.Property(e => e.Title).HasMaxLength(200).IsRequired();
            entity.Property(e => e.Content).HasMaxLength(2000).IsRequired();
            entity.Property(e => e.PromoCode).HasMaxLength(50);
            entity.Property(e => e.ReferenceId).HasMaxLength(100);
            entity.Property(e => e.ReadAt).HasColumnType("datetime(6)");
            entity.Property(e => e.CreatedAt).HasColumnType("datetime(6)");
            entity.HasOne(e => e.Customer)
                .WithMany()
                .HasForeignKey(e => e.CustomerId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Seed initial customer corresponding to seed user customer in AuthService
        var defaultCustUserId = Guid.Parse("44444444-4444-4444-4444-444444444444");

        modelBuilder.Entity<Customer>().HasData(
            new Customer
            {
                Id = 1,
                UserId = defaultCustUserId,
                FullName = "Nguyễn Văn Khách",
                PhoneNumber = "0900000004",
                Email = "customer@gmail.com",
                Address = "170 An Dương Vương, TP. Quy Nhơn",
                Points = 120,
                TotalSpent = 1200000,
                Tier = "Bạc",
                IsActive = true,
                CreatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
            },
            new Customer
            {
                Id = 2,
                UserId = null,
                FullName = "Trần Thị Mai (Khách vãng lai)",
                PhoneNumber = "0987654321",
                Email = "mai.tran@gmail.com",
                Address = "TP. Quy Nhơn",
                Points = 35,
                TotalSpent = 350000,
                Tier = "Thường",
                IsActive = true,
                CreatedAt = new DateTime(2026, 1, 5, 0, 0, 0, DateTimeKind.Utc)
            }
        );
    }
}
