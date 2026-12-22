using CustomerService.Data;
using CustomerService.Models;
using Microsoft.EntityFrameworkCore;

namespace CustomerService.Repositories;

/// <summary>
/// Cài đặt truy xuất dữ liệu khách hàng bằng EF Core.
/// </summary>
public class CustomerRepository : ICustomerRepository
{
    private readonly CustomerDbContext _context;

    public CustomerRepository(CustomerDbContext context)
    {
        _context = context;
    }

    public async Task<(List<Customer> Items, int TotalItems)> GetPagedAsync(
        string? search,
        string? tier,
        bool? isActive,
        bool includeInactive,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var query = _context.Customers.AsNoTracking().AsQueryable();

        // Thu ngân chỉ được xem khách hàng đang hoạt động; Admin có thể lọc theo isActive hoặc xem tất cả
        if (!includeInactive)
        {
            query = query.Where(c => c.IsActive);
        }
        else if (isActive.HasValue)
        {
            query = query.Where(c => c.IsActive == isActive.Value);
        }

        if (!string.IsNullOrWhiteSpace(tier))
        {
            var t = tier.Trim().ToLower();
            query = query.Where(c => c.Tier.ToLower() == t);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var trimmed = search.Trim();
            var lower = trimmed.ToLower();
            var hasId = int.TryParse(trimmed, out var customerId);

            query = query.Where(c =>
                (hasId && c.Id == customerId) ||
                c.FullName.ToLower().Contains(lower) ||
                (c.PhoneNumber != null && c.PhoneNumber.Contains(trimmed)) ||
                c.Email.ToLower().Contains(lower));
        }

        var totalItems = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(c => c.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalItems);
    }

    public Task<Customer?> GetByIdAsync(int id, CancellationToken ct = default) =>
        _context.Customers.FirstOrDefaultAsync(c => c.Id == id, ct);

    public Task<Customer?> GetByPhoneAsync(string phoneNumber, CancellationToken ct = default) =>
        _context.Customers.FirstOrDefaultAsync(c => c.PhoneNumber == phoneNumber, ct);

    public Task<Customer?> GetByUserIdAsync(Guid userId, CancellationToken ct = default) =>
        _context.Customers.FirstOrDefaultAsync(c => c.UserId == userId, ct);

    public Task<bool> ExistsByPhoneAsync(string phoneNumber, int? excludeCustomerId = null, CancellationToken ct = default) =>
        _context.Customers.AnyAsync(c =>
            c.PhoneNumber == phoneNumber &&
            (!excludeCustomerId.HasValue || c.Id != excludeCustomerId.Value), ct);

    public Task<bool> ExistsByUserIdAsync(Guid userId, int? excludeCustomerId = null, CancellationToken ct = default) =>
        _context.Customers.AnyAsync(c =>
            c.UserId == userId &&
            (!excludeCustomerId.HasValue || c.Id != excludeCustomerId.Value), ct);

    public async Task AddCustomerAsync(Customer customer, CancellationToken ct = default) =>
        await _context.Customers.AddAsync(customer, ct);

    public async Task AddPointHistoryAsync(PointHistory history, CancellationToken ct = default) =>
        await _context.PointHistories.AddAsync(history, ct);

    public Task<PointHistory?> GetPointHistoryByOrderAndTypeAsync(
        int customerId,
        string orderId,
        string transactionType,
        CancellationToken ct = default) =>
        _context.PointHistories.FirstOrDefaultAsync(h =>
            h.CustomerId == customerId &&
            h.ReferenceId == orderId &&
            h.TransactionType == transactionType, ct);

    public async Task<(List<PointHistory> Items, int TotalItems)> GetPointHistoriesPagedAsync(
        int customerId,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var query = _context.PointHistories
            .AsNoTracking()
            .Where(h => h.CustomerId == customerId);

        var totalItems = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(h => h.CreatedAt)
            .ThenByDescending(h => h.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalItems);
    }

    public Task<List<Customer>> GetAllForStatsAsync(CancellationToken ct = default) =>
        _context.Customers.AsNoTracking().ToListAsync(ct);

    public Task<List<Customer>> GetByIdsAsync(List<int> ids, CancellationToken ct = default) =>
        _context.Customers.AsNoTracking().Where(c => ids.Contains(c.Id)).ToListAsync(ct);

    public async Task ExecuteInTransactionAsync(Func<Task> action, CancellationToken ct = default)
    {
        // EF InMemory không hỗ trợ transaction; chỉ mở transaction với DB quan hệ (MySQL/SQLite)
        if (!_context.Database.IsRelational())
        {
            await action();
            return;
        }

        await using var transaction = await _context.Database.BeginTransactionAsync(ct);
        try
        {
            await action();
            await transaction.CommitAsync(ct);
        }
        catch
        {
            await transaction.RollbackAsync(ct);
            throw;
        }
    }

    public async Task<bool> TryDeductPointsAtomicAsync(int customerId, int points, CancellationToken ct = default)
    {
        if (!_context.Database.IsRelational())
        {
            var c = await _context.Customers.FirstOrDefaultAsync(x => x.Id == customerId && x.Points >= points, ct);
            if (c == null) return false;
            c.Points -= points;
            await _context.SaveChangesAsync(ct);
            return true;
        }

        // UPDATE nguyên tử có điều kiện để tránh âm điểm khi gọi đồng thời
        var affected = await _context.Customers
            .Where(c => c.Id == customerId && c.Points >= points)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Points, c => c.Points - points), ct);
        return affected > 0;
    }

    public async Task<Customer?> AddPointsAtomicAsync(int customerId, int points, decimal orderTotal, CancellationToken ct = default)
    {
        if (!_context.Database.IsRelational())
        {
            var c = await _context.Customers.FirstOrDefaultAsync(x => x.Id == customerId, ct);
            if (c == null) return null;
            c.Points += points;
            c.TotalSpent += orderTotal;
            c.UpdateTier();
            await _context.SaveChangesAsync(ct);
            return c;
        }

        var affected = await _context.Customers
            .Where(c => c.Id == customerId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(c => c.Points, c => c.Points + points)
                .SetProperty(c => c.TotalSpent, c => c.TotalSpent + orderTotal), ct);
        if (affected == 0) return null;

        _context.ChangeTracker.Clear();
        var updated = await _context.Customers.FirstOrDefaultAsync(x => x.Id == customerId, ct);
        if (updated != null)
        {
            var oldTier = updated.Tier;
            updated.UpdateTier();
            if (updated.Tier != oldTier)
            {
                await _context.SaveChangesAsync(ct);
            }
        }
        return updated;
    }

    public async Task<Customer?> RollbackPointsAtomicAsync(
        int customerId,
        int pointsToDeduct,
        int pointsToRefund,
        decimal spentToDeduct,
        CancellationToken ct = default)
    {
        if (!_context.Database.IsRelational())
        {
            var c = await _context.Customers.FirstOrDefaultAsync(x => x.Id == customerId, ct);
            if (c == null) return null;
            c.Points = Math.Max(0, c.Points - pointsToDeduct) + pointsToRefund;
            c.TotalSpent = Math.Max(0m, c.TotalSpent - spentToDeduct);
            await _context.SaveChangesAsync(ct);
            return c;
        }

        var affected = await _context.Customers
            .Where(c => c.Id == customerId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(c => c.Points, c => (c.Points >= pointsToDeduct ? c.Points - pointsToDeduct : 0) + pointsToRefund)
                .SetProperty(c => c.TotalSpent, c => c.TotalSpent >= spentToDeduct ? c.TotalSpent - spentToDeduct : 0m), ct);
        if (affected == 0) return null;

        _context.ChangeTracker.Clear();
        return await _context.Customers.FirstOrDefaultAsync(x => x.Id == customerId, ct);
    }

    public void ClearTracker() => _context.ChangeTracker.Clear();

    public Task<int> SaveChangesAsync(CancellationToken ct = default) =>
        _context.SaveChangesAsync(ct);
}
