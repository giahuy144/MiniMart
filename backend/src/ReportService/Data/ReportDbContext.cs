using Microsoft.EntityFrameworkCore;
using ReportService.Models;

namespace ReportService.Data;

/// <summary>
/// DbContext riêng của ReportService, chỉ lưu bảng ReportHistories.
/// </summary>
public class ReportDbContext : DbContext
{
    public ReportDbContext(DbContextOptions<ReportDbContext> options) : base(options) { }

    public DbSet<ReportHistory> ReportHistories => Set<ReportHistory>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<ReportHistory>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.ReportType).HasMaxLength(30).IsRequired();
            entity.Property(e => e.ParametersJson).HasMaxLength(1000).IsRequired();
            entity.Property(e => e.CreatedByUserId).HasMaxLength(64).IsRequired();
            entity.Property(e => e.CreatedByName).HasMaxLength(150).IsRequired();
            entity.Property(e => e.Status).HasMaxLength(20).IsRequired();

            entity.HasIndex(e => e.CreatedAtUtc);
            entity.HasIndex(e => new { e.ReportType, e.CreatedAtUtc });
        });
    }
}
