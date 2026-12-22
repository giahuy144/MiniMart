using CustomerService.Models;

namespace CustomerService.Repositories;

/// <summary>
/// Giao diện truy xuất dữ liệu khách hàng và lịch sử điểm.
/// </summary>
public interface ICustomerRepository
{
    Task<(List<Customer> Items, int TotalItems)> GetPagedAsync(
        string? search,
        string? tier,
        bool? isActive,
        bool includeInactive,
        int page,
        int pageSize,
        CancellationToken ct = default);

    Task<Customer?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<Customer?> GetByPhoneAsync(string phoneNumber, CancellationToken ct = default);
    Task<Customer?> GetByUserIdAsync(Guid userId, CancellationToken ct = default);
    Task<bool> ExistsByPhoneAsync(string phoneNumber, int? excludeCustomerId = null, CancellationToken ct = default);
    Task<bool> ExistsByUserIdAsync(Guid userId, int? excludeCustomerId = null, CancellationToken ct = default);
    Task AddCustomerAsync(Customer customer, CancellationToken ct = default);
    Task AddPointHistoryAsync(PointHistory history, CancellationToken ct = default);
    Task<PointHistory?> GetPointHistoryByOrderAndTypeAsync(int customerId, string orderId, string transactionType, CancellationToken ct = default);
    Task<(List<PointHistory> Items, int TotalItems)> GetPointHistoriesPagedAsync(int customerId, int page, int pageSize, CancellationToken ct = default);
    Task<List<Customer>> GetAllForStatsAsync(CancellationToken ct = default);
    Task<List<Customer>> GetByIdsAsync(List<int> ids, CancellationToken ct = default);
    Task ExecuteInTransactionAsync(Func<Task> action, CancellationToken ct = default);
    Task<bool> TryDeductPointsAtomicAsync(int customerId, int points, CancellationToken ct = default);
    Task<Customer?> AddPointsAtomicAsync(int customerId, int points, decimal orderTotal, CancellationToken ct = default);
    Task<Customer?> RollbackPointsAtomicAsync(int customerId, int pointsToDeduct, int pointsToRefund, decimal spentToDeduct, CancellationToken ct = default);
    void ClearTracker();
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}
