using CustomerService.DTOs;
using CustomerService.Models;
using CustomerService.Options;
using CustomerService.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MiniMart.Shared.Responses;

namespace CustomerService.Services;

/// <summary>
/// Xử lý nghiệp vụ khách hàng, điểm tích lũy và xếp hạng thành viên.
/// </summary>
public class CustomerManagementService : ICustomerManagementService
{
    private const int MaxConcurrencyRetries = 3;
    private readonly ICustomerRepository _repository;
    private readonly LoyaltySettings _loyalty;
    private readonly IOrderHistoryClient? _orderHistoryClient;

    public CustomerManagementService(
        ICustomerRepository repository,
        IOptions<LoyaltySettings>? loyaltyOptions = null,
        IOrderHistoryClient? orderHistoryClient = null)
    {
        _repository = repository;
        _loyalty = loyaltyOptions?.Value ?? new LoyaltySettings();
        _orderHistoryClient = orderHistoryClient;
    }

    public async Task<PagedResponse<CustomerDto>> GetCustomersAsync(
        string? search,
        string? tier,
        bool? isActive,
        int page,
        int pageSize,
        bool includeInactive,
        CancellationToken ct = default)
    {
        var normalizedPage = Math.Max(1, page);
        var normalizedPageSize = Math.Clamp(pageSize, 1, 100);

        var (items, totalItems) = await _repository.GetPagedAsync(
            search, tier, isActive, includeInactive, normalizedPage, normalizedPageSize, ct);

        var dtos = items.Select(c => MapToDto(c)).ToList();
        return PagedResponse<CustomerDto>.Create(dtos, totalItems, normalizedPage, normalizedPageSize);
    }

    public async Task<ServiceResult<CustomerDto>> GetCustomerByIdAsync(int id, bool includeInactive = true, CancellationToken ct = default)
    {
        var customer = await _repository.GetByIdAsync(id, ct);
        if (customer == null || (!includeInactive && !customer.IsActive))
        {
            return new ServiceResult<CustomerDto>(
                ApiResponse<CustomerDto>.Fail("Không tìm thấy khách hàng."), 404);
        }

        return new ServiceResult<CustomerDto>(ApiResponse<CustomerDto>.Ok(MapToDto(customer)));
    }

    public async Task<ServiceResult<CustomerDto>> GetByPhoneAsync(string phone, bool includeInactive = true, CancellationToken ct = default)
    {
        var normalizedPhone = NormalizePhone(phone);
        if (normalizedPhone == null)
        {
            return new ServiceResult<CustomerDto>(
                ApiResponse<CustomerDto>.Fail("Số điện thoại tìm kiếm không hợp lệ."), 400);
        }

        var customer = await _repository.GetByPhoneAsync(normalizedPhone, ct);
        if (customer == null || (!includeInactive && !customer.IsActive))
        {
            return new ServiceResult<CustomerDto>(
                ApiResponse<CustomerDto>.Fail($"Không tìm thấy khách hàng với số điện thoại: {phone}"), 404);
        }

        return new ServiceResult<CustomerDto>(ApiResponse<CustomerDto>.Ok(MapToDto(customer)));
    }

    public async Task<ServiceResult<CustomerDto>> GetByUserIdAsync(Guid userId, bool includeInactive = true, CancellationToken ct = default)
    {
        var customer = await _repository.GetByUserIdAsync(userId, ct);
        if (customer == null || (!includeInactive && !customer.IsActive))
        {
            return new ServiceResult<CustomerDto>(
                ApiResponse<CustomerDto>.Fail("Không tìm thấy thông tin khách hàng cho tài khoản này."), 404);
        }

        return new ServiceResult<CustomerDto>(ApiResponse<CustomerDto>.Ok(MapToDto(customer)));
    }

    public async Task<ServiceResult<CustomerDto>> GetOrCreateMeAsync(
        Guid userId,
        string? fullNameFromClaim,
        string? emailFromClaim,
        CancellationToken ct = default)
    {
        var customer = await _repository.GetByUserIdAsync(userId, ct);
        if (customer != null)
        {
            return BuildMeResult(customer);
        }

        // Tự động khởi tạo hồ sơ khách hàng từ JWT claims khi đăng nhập lần đầu
        var newCustomer = new Customer
        {
            UserId = userId,
            FullName = string.IsNullOrWhiteSpace(fullNameFromClaim) ? "Khách hàng" : fullNameFromClaim.Trim(),
            PhoneNumber = null,
            Email = emailFromClaim?.Trim() ?? string.Empty,
            Address = string.Empty,
            Points = 0,
            TotalSpent = 0,
            Tier = "Thường",
            IsActive = true,
            Version = 1,
            CreatedAt = DateTime.UtcNow
        };

        try
        {
            await _repository.AddCustomerAsync(newCustomer, ct);
            await _repository.SaveChangesAsync(ct);

            return new ServiceResult<CustomerDto>(
                ApiResponse<CustomerDto>.Ok(MapToDto(newCustomer), "Khởi tạo hồ sơ khách hàng thành công."));
        }
        catch (DbUpdateException)
        {
            // Xử lý race condition khi 2 request /me cùng lúc đụng unique index UserId
            _repository.ClearTracker();
            var existing = await _repository.GetByUserIdAsync(userId, ct);
            if (existing != null)
            {
                return BuildMeResult(existing);
            }

            throw;
        }
    }

    public async Task<ServiceResult<CustomerDto>> UpdateMeAsync(Guid userId, UpdateCustomerDto dto, CancellationToken ct = default)
    {
        var customer = await _repository.GetByUserIdAsync(userId, ct);
        if (customer == null)
        {
            return new ServiceResult<CustomerDto>(
                ApiResponse<CustomerDto>.Fail("Không tìm thấy hồ sơ khách hàng cho tài khoản này."), 404);
        }

        if (!customer.IsActive)
        {
            return new ServiceResult<CustomerDto>(
                ApiResponse<CustomerDto>.Fail("Tài khoản khách hàng của bạn đã bị vô hiệu hóa."), 403);
        }

        return await ApplyProfileUpdateAsync(customer, dto, ct);
    }

    public async Task<ServiceResult<CustomerDto>> UpdateCustomerAsync(int id, UpdateCustomerDto dto, CancellationToken ct = default)
    {
        var customer = await _repository.GetByIdAsync(id, ct);
        if (customer == null)
        {
            return new ServiceResult<CustomerDto>(
                ApiResponse<CustomerDto>.Fail("Không tìm thấy khách hàng."), 404);
        }

        return await ApplyProfileUpdateAsync(customer, dto, ct);
    }

    public async Task<ServiceResult<CustomerDto>> UpdateStatusAsync(int id, bool isActive, CancellationToken ct = default)
    {
        var customer = await _repository.GetByIdAsync(id, ct);
        if (customer == null)
        {
            return new ServiceResult<CustomerDto>(
                ApiResponse<CustomerDto>.Fail("Không tìm thấy khách hàng."), 404);
        }

        customer.IsActive = isActive;
        customer.Version++;
        await _repository.SaveChangesAsync(ct);

        var message = customer.IsActive
            ? "Đã kích hoạt lại hồ sơ khách hàng."
            : "Đã vô hiệu hóa hồ sơ khách hàng.";

        return new ServiceResult<CustomerDto>(ApiResponse<CustomerDto>.Ok(MapToDto(customer), message));
    }

    public async Task<ServiceResult<CustomerDto>> CreateCustomerAsync(CreateCustomerDto dto, CancellationToken ct = default)
    {
        var phone = NormalizePhone(dto.PhoneNumber);
        if (phone != null && await _repository.ExistsByPhoneAsync(phone, ct: ct))
        {
            return new ServiceResult<CustomerDto>(
                ApiResponse<CustomerDto>.Fail("Số điện thoại này đã được đăng ký khách hàng."), 409);
        }

        if (dto.UserId.HasValue && await _repository.ExistsByUserIdAsync(dto.UserId.Value, ct: ct))
        {
            return new ServiceResult<CustomerDto>(
                ApiResponse<CustomerDto>.Fail("Tài khoản người dùng này đã được liên kết với một hồ sơ khách hàng khác."), 409);
        }

        var customer = new Customer
        {
            UserId = dto.UserId,
            FullName = dto.FullName.Trim(),
            PhoneNumber = phone,
            Email = dto.Email.Trim(),
            Address = dto.Address.Trim(),
            Points = 0,
            TotalSpent = 0,
            Tier = "Thường",
            IsActive = true,
            Version = 1,
            CreatedAt = DateTime.UtcNow
        };

        await _repository.AddCustomerAsync(customer, ct);
        await _repository.SaveChangesAsync(ct);

        return new ServiceResult<CustomerDto>(
            ApiResponse<CustomerDto>.Ok(MapToDto(customer), "Tạo khách hàng thành công."), 201);
    }

    public Task<ServiceResult<CustomerDto>> AddPointsAsync(
        int id,
        AddPointsRequestDto request,
        bool allowCustomPoints = true,
        CancellationToken ct = default)
    {
        var orderId = request.OrderId.Trim();

        if (request.CustomPoints.HasValue && !allowCustomPoints)
        {
            return Task.FromResult(new ServiceResult<CustomerDto>(
                ApiResponse<CustomerDto>.Fail("Chỉ Admin hoặc hệ thống nội bộ mới được phép chỉ định điểm tùy chỉnh (CustomPoints)."), 403));
        }

        return ExecuteWithRetryAsync(
            async () =>
            {
                var customer = await _repository.GetByIdAsync(id, ct);
                if (customer == null)
                {
                    return new ServiceResult<CustomerDto>(
                        ApiResponse<CustomerDto>.Fail("Không tìm thấy khách hàng."), 404);
                }

                // Chống trường hợp rollback đến trước add do gọi bất đồng bộ
                if (await HasRollbackAsync(id, orderId, ct))
                {
                    return new ServiceResult<CustomerDto>(
                        ApiResponse<CustomerDto>.Fail("Đơn hàng này đã bị hủy/hoàn điểm trước đó, không thể tích điểm."), 409);
                }

                // Kiểm tra idempotent: mỗi (CustomerId, OrderId, "Earn") chỉ cộng tối đa 1 lần
                var existing = await _repository.GetPointHistoryByOrderAndTypeAsync(id, orderId, "Earn", ct);
                if (existing != null)
                {
                    return new ServiceResult<CustomerDto>(
                        ApiResponse<CustomerDto>.Ok(MapToDto(customer, alreadyProcessed: true), "Đơn hàng này đã được tích điểm trước đó."));
                }

                int pointsEarned = request.CustomPoints
                    ?? (int)Math.Floor(request.OrderTotal / _loyalty.EarnVndPerPoint);

                await _repository.ExecuteInTransactionAsync(async () =>
                {
                    customer.Points += pointsEarned;
                    customer.TotalSpent += request.OrderTotal;
                    customer.UpdateTier();
                    customer.Version++;

                    await _repository.AddPointHistoryAsync(new PointHistory
                    {
                        CustomerId = customer.Id,
                        PointsChanged = pointsEarned,
                        PointsBalanceAfter = customer.Points,
                        TransactionType = "Earn",
                        ReferenceId = orderId,
                        Reason = $"Tích điểm đơn hàng #{orderId}",
                        CreatedAt = DateTime.UtcNow
                    }, ct);

                    await _repository.SaveChangesAsync(ct);
                }, ct);

                return new ServiceResult<CustomerDto>(
                    ApiResponse<CustomerDto>.Ok(MapToDto(customer, alreadyProcessed: false), $"Đã tích thêm {pointsEarned} điểm thành công."));
            },
            async () =>
            {
                var customer = await _repository.GetByIdAsync(id, ct);
                var existing = await _repository.GetPointHistoryByOrderAndTypeAsync(id, orderId, "Earn", ct);
                if (customer != null && existing != null)
                {
                    return new ServiceResult<CustomerDto>(
                        ApiResponse<CustomerDto>.Ok(MapToDto(customer, alreadyProcessed: true), "Đơn hàng này đã được tích điểm trước đó."));
                }

                return null;
            },
            ct);
    }

    public Task<ServiceResult<RedeemPointsResponseDto>> RedeemPointsAsync(int id, RedeemPointsRequestDto request, CancellationToken ct = default)
    {
        var orderId = request.OrderId.Trim();

        return ExecuteWithRetryAsync(
            async () =>
            {
                var customer = await _repository.GetByIdAsync(id, ct);
                if (customer == null)
                {
                    return new ServiceResult<RedeemPointsResponseDto>(
                        ApiResponse<RedeemPointsResponseDto>.Fail("Không tìm thấy khách hàng."), 404);
                }

                // Chống trường hợp đơn đã bị rollback trước đó
                if (await HasRollbackAsync(id, orderId, ct))
                {
                    return new ServiceResult<RedeemPointsResponseDto>(
                        ApiResponse<RedeemPointsResponseDto>.Fail("Đơn hàng này đã bị hủy/hoàn điểm trước đó, không thể đổi điểm."), 409);
                }

                // Kiểm tra idempotent theo (CustomerId, OrderId, "Redeem")
                var existing = await _repository.GetPointHistoryByOrderAndTypeAsync(id, orderId, "Redeem", ct);
                if (existing != null)
                {
                    var redeemed = Math.Abs(existing.PointsChanged);
                    return new ServiceResult<RedeemPointsResponseDto>(
                        ApiResponse<RedeemPointsResponseDto>.Ok(new RedeemPointsResponseDto
                        {
                            CustomerId = customer.Id,
                            OrderId = orderId,
                            PointsRedeemed = redeemed,
                            DiscountAmount = redeemed * _loyalty.RedeemVndPerPoint,
                            RemainingPoints = customer.Points,
                            AlreadyProcessed = true
                        }, "Đơn hàng này đã áp dụng đổi điểm trước đó."));
                }

                if (!customer.IsActive)
                {
                    return new ServiceResult<RedeemPointsResponseDto>(
                        ApiResponse<RedeemPointsResponseDto>.Fail("Khách hàng đã bị vô hiệu hóa, không thể đổi điểm."), 400);
                }

                if (request.Points < _loyalty.MinRedeemPoints)
                {
                    return new ServiceResult<RedeemPointsResponseDto>(
                        ApiResponse<RedeemPointsResponseDto>.Fail($"Số điểm đổi tối thiểu là {_loyalty.MinRedeemPoints} điểm."), 400);
                }

                if (request.Points > customer.Points)
                {
                    return new ServiceResult<RedeemPointsResponseDto>(
                        ApiResponse<RedeemPointsResponseDto>.Fail($"Số điểm hiện có ({customer.Points}) không đủ để đổi {request.Points} điểm."), 400);
                }

                var discountAmount = request.Points * _loyalty.RedeemVndPerPoint;
                if (discountAmount > request.OrderTotal)
                {
                    return new ServiceResult<RedeemPointsResponseDto>(
                        ApiResponse<RedeemPointsResponseDto>.Fail("Số tiền quy đổi từ điểm không được vượt quá giá trị đơn hàng."), 400);
                }

                await _repository.ExecuteInTransactionAsync(async () =>
                {
                    customer.Points -= request.Points;
                    customer.Version++;

                    await _repository.AddPointHistoryAsync(new PointHistory
                    {
                        CustomerId = customer.Id,
                        PointsChanged = -request.Points,
                        PointsBalanceAfter = customer.Points,
                        TransactionType = "Redeem",
                        ReferenceId = orderId,
                        Reason = $"Đổi {request.Points} điểm giảm {discountAmount:N0}đ cho đơn #{orderId}",
                        CreatedAt = DateTime.UtcNow
                    }, ct);

                    await _repository.SaveChangesAsync(ct);
                }, ct);

                return new ServiceResult<RedeemPointsResponseDto>(
                    ApiResponse<RedeemPointsResponseDto>.Ok(new RedeemPointsResponseDto
                    {
                        CustomerId = customer.Id,
                        OrderId = orderId,
                        PointsRedeemed = request.Points,
                        DiscountAmount = discountAmount,
                        RemainingPoints = customer.Points,
                        AlreadyProcessed = false
                    }, "Đổi điểm giảm giá thành công."));
            },
            async () =>
            {
                var customer = await _repository.GetByIdAsync(id, ct);
                var existing = await _repository.GetPointHistoryByOrderAndTypeAsync(id, orderId, "Redeem", ct);
                if (customer != null && existing != null)
                {
                    var redeemed = Math.Abs(existing.PointsChanged);
                    return new ServiceResult<RedeemPointsResponseDto>(
                        ApiResponse<RedeemPointsResponseDto>.Ok(new RedeemPointsResponseDto
                        {
                            CustomerId = customer.Id,
                            OrderId = orderId,
                            PointsRedeemed = redeemed,
                            DiscountAmount = redeemed * _loyalty.RedeemVndPerPoint,
                            RemainingPoints = customer.Points,
                            AlreadyProcessed = true
                        }, "Đơn hàng này đã áp dụng đổi điểm trước đó."));
                }

                return null;
            },
            ct);
    }

    public Task<ServiceResult<bool>> RollbackPointsAsync(int id, RollbackPointsRequestDto request, CancellationToken ct = default)
    {
        var orderId = request.OrderId.Trim();

        return ExecuteWithRetryAsync(
            async () =>
            {
                // Cho phép hoàn điểm kể cả khi khách đang IsActive = false (hủy đơn cũ)
                var customer = await _repository.GetByIdAsync(id, ct);
                if (customer == null)
                {
                    return new ServiceResult<bool>(
                        ApiResponse<bool>.Fail("Không tìm thấy khách hàng."), 404);
                }

                var existingRollback = await _repository.GetPointHistoryByOrderAndTypeAsync(id, orderId, "Rollback", ct);
                var existingRedeemRefund = await _repository.GetPointHistoryByOrderAndTypeAsync(id, orderId, "RedeemRefund", ct);
                if (existingRollback != null || existingRedeemRefund != null)
                {
                    return new ServiceResult<bool>(
                        ApiResponse<bool>.Ok(true, "Đơn hàng này đã được hoàn điểm trước đó."));
                }

                var earnHistory = await _repository.GetPointHistoryByOrderAndTypeAsync(id, orderId, "Earn", ct);
                var redeemHistory = await _repository.GetPointHistoryByOrderAndTypeAsync(id, orderId, "Redeem", ct);

                await _repository.ExecuteInTransactionAsync(async () =>
                {
                    // Trường hợp đơn chưa có Earn lẫn Redeem: vẫn ghi Rollback với PointsChanged = 0 để đánh dấu đã hủy (idempotent)
                    if (earnHistory == null && redeemHistory == null)
                    {
                        await _repository.AddPointHistoryAsync(new PointHistory
                        {
                            CustomerId = customer.Id,
                            PointsChanged = 0,
                            PointsBalanceAfter = customer.Points,
                            TransactionType = "Rollback",
                            ReferenceId = orderId,
                            Reason = $"Đánh dấu hủy đơn #{orderId} (chưa có giao dịch tích/đổi điểm)",
                            CreatedAt = DateTime.UtcNow
                        }, ct);

                        customer.Version++;
                        await _repository.SaveChangesAsync(ct);
                        return;
                    }

                    bool changed = false;

                    // 1. Hoàn điểm đã tích (Earn): trừ điểm (kẹp về 0), trừ TotalSpent (kẹp về 0), KHÔNG hạ Tier
                    if (earnHistory != null && earnHistory.PointsChanged > 0)
                    {
                        var actualDeducted = Math.Min(customer.Points, earnHistory.PointsChanged);
                        customer.Points -= actualDeducted;

                        var spentToDeduct = request.OrderTotal ?? (earnHistory.PointsChanged * _loyalty.EarnVndPerPoint);
                        customer.TotalSpent = Math.Max(0m, customer.TotalSpent - spentToDeduct);

                        await _repository.AddPointHistoryAsync(new PointHistory
                        {
                            CustomerId = customer.Id,
                            PointsChanged = -actualDeducted,
                            PointsBalanceAfter = customer.Points,
                            TransactionType = "Rollback",
                            ReferenceId = orderId,
                            Reason = $"Hoàn điểm đã tích do hủy đơn #{orderId} ({request.Reason})",
                            CreatedAt = DateTime.UtcNow
                        }, ct);

                        changed = true;
                    }

                    // 2. Hoàn lại điểm đã đổi giảm giá (Redeem) bằng giao dịch RedeemRefund
                    if (redeemHistory != null && redeemHistory.PointsChanged < 0)
                    {
                        var pointsToRefund = Math.Abs(redeemHistory.PointsChanged);
                        customer.Points += pointsToRefund;

                        await _repository.AddPointHistoryAsync(new PointHistory
                        {
                            CustomerId = customer.Id,
                            PointsChanged = pointsToRefund,
                            PointsBalanceAfter = customer.Points,
                            TransactionType = "RedeemRefund",
                            ReferenceId = orderId,
                            Reason = $"Hoàn lại {pointsToRefund} điểm đã đổi do hủy đơn #{orderId}",
                            CreatedAt = DateTime.UtcNow
                        }, ct);

                        changed = true;
                    }

                    if (changed)
                    {
                        customer.Version++;
                        await _repository.SaveChangesAsync(ct);
                    }
                }, ct);

                return new ServiceResult<bool>(ApiResponse<bool>.Ok(true, "Hoàn điểm thành công."));
            },
            async () =>
            {
                var existingRollback = await _repository.GetPointHistoryByOrderAndTypeAsync(id, orderId, "Rollback", ct);
                var existingRedeemRefund = await _repository.GetPointHistoryByOrderAndTypeAsync(id, orderId, "RedeemRefund", ct);
                if (existingRollback != null || existingRedeemRefund != null)
                {
                    return new ServiceResult<bool>(
                        ApiResponse<bool>.Ok(true, "Đơn hàng này đã được hoàn điểm trước đó."));
                }

                return null;
            },
            ct);
    }

    public async Task<ServiceResult<PagedResponse<PointHistoryDto>>> GetPointsHistoryAsync(
        int id,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var customer = await _repository.GetByIdAsync(id, ct);
        if (customer == null)
        {
            return new ServiceResult<PagedResponse<PointHistoryDto>>(
                ApiResponse<PagedResponse<PointHistoryDto>>.Fail("Không tìm thấy khách hàng."), 404);
        }

        var paged = await BuildPagedHistoryAsync(id, page, pageSize, ct);
        return new ServiceResult<PagedResponse<PointHistoryDto>>(ApiResponse<PagedResponse<PointHistoryDto>>.Ok(paged));
    }

    public async Task<ServiceResult<PagedResponse<PointHistoryDto>>> GetMyPointsHistoryAsync(
        Guid userId,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var customer = await _repository.GetByUserIdAsync(userId, ct);
        if (customer == null)
        {
            return new ServiceResult<PagedResponse<PointHistoryDto>>(
                ApiResponse<PagedResponse<PointHistoryDto>>.Fail("Không tìm thấy hồ sơ khách hàng."), 404);
        }

        if (!customer.IsActive)
        {
            return new ServiceResult<PagedResponse<PointHistoryDto>>(
                ApiResponse<PagedResponse<PointHistoryDto>>.Fail("Tài khoản khách hàng của bạn đã bị vô hiệu hóa."), 403);
        }

        var paged = await BuildPagedHistoryAsync(customer.Id, page, pageSize, ct);
        return new ServiceResult<PagedResponse<PointHistoryDto>>(ApiResponse<PagedResponse<PointHistoryDto>>.Ok(paged));
    }

    public async Task<ServiceResult<PagedResponse<CustomerOrderDto>>> GetCustomerOrdersAsync(
        int id,
        bool includeInactive,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var customer = await _repository.GetByIdAsync(id, ct);
        if (customer == null || (!includeInactive && !customer.IsActive))
        {
            return new ServiceResult<PagedResponse<CustomerOrderDto>>(
                ApiResponse<PagedResponse<CustomerOrderDto>>.Fail("Không tìm thấy khách hàng."), 404);
        }

        if (_orderHistoryClient == null)
        {
            return new ServiceResult<PagedResponse<CustomerOrderDto>>(
                ApiResponse<PagedResponse<CustomerOrderDto>>.Fail("Dịch vụ đơn hàng chưa được cấu hình."), 503);
        }

        return await _orderHistoryClient.GetCustomerOrdersAsync(customer.Id, Math.Max(1, page), Math.Clamp(pageSize, 1, 100), ct);
    }

    public async Task<ServiceResult<PagedResponse<CustomerOrderDto>>> GetMyOrdersAsync(
        Guid userId,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var customer = await _repository.GetByUserIdAsync(userId, ct);
        if (customer == null)
        {
            return new ServiceResult<PagedResponse<CustomerOrderDto>>(
                ApiResponse<PagedResponse<CustomerOrderDto>>.Fail("Không tìm thấy hồ sơ khách hàng."), 404);
        }

        if (!customer.IsActive)
        {
            return new ServiceResult<PagedResponse<CustomerOrderDto>>(
                ApiResponse<PagedResponse<CustomerOrderDto>>.Fail("Tài khoản khách hàng của bạn đã bị vô hiệu hóa."), 403);
        }

        if (_orderHistoryClient == null)
        {
            return new ServiceResult<PagedResponse<CustomerOrderDto>>(
                ApiResponse<PagedResponse<CustomerOrderDto>>.Fail("Dịch vụ đơn hàng chưa được cấu hình."), 503);
        }

        return await _orderHistoryClient.GetCustomerOrdersAsync(customer.Id, Math.Max(1, page), Math.Clamp(pageSize, 1, 100), ct);
    }

    public async Task<ServiceResult<CustomerTierStatsDto>> GetTierStatsAsync(CancellationToken ct = default)
    {
        var customers = await _repository.GetAllForStatsAsync(ct);
        var defaultTiers = new[] { "Thường", "Bạc", "Vàng", "Kim Cương" };

        var tierGroups = customers
            .GroupBy(c => c.Tier)
            .ToDictionary(
                g => g.Key,
                g => new TierCountDto
                {
                    Tier = g.Key,
                    ActiveCount = g.Count(x => x.IsActive),
                    InactiveCount = g.Count(x => !x.IsActive)
                });

        var tiers = new List<TierCountDto>();
        foreach (var t in defaultTiers)
        {
            tiers.Add(tierGroups.TryGetValue(t, out var found)
                ? found
                : new TierCountDto { Tier = t, ActiveCount = 0, InactiveCount = 0 });
        }

        // Bổ sung nếu có hạng khác ngoài danh sách chuẩn
        foreach (var kv in tierGroups.Where(k => !defaultTiers.Contains(k.Key)))
        {
            tiers.Add(kv.Value);
        }

        return new ServiceResult<CustomerTierStatsDto>(ApiResponse<CustomerTierStatsDto>.Ok(new CustomerTierStatsDto
        {
            TotalCustomers = customers.Count,
            ActiveCustomers = customers.Count(c => c.IsActive),
            InactiveCustomers = customers.Count(c => !c.IsActive),
            Tiers = tiers
        }));
    }

    public async Task<ServiceResult<List<CustomerLookupItemDto>>> LookupCustomersAsync(List<int> customerIds, CancellationToken ct = default)
    {
        var distinctIds = customerIds.Where(id => id > 0).Distinct().ToList();
        if (distinctIds.Count > 500)
        {
            return new ServiceResult<List<CustomerLookupItemDto>>(
                ApiResponse<List<CustomerLookupItemDto>>.Fail("Chỉ hỗ trợ tra cứu tối đa 500 khách hàng mỗi lần."), 400);
        }

        if (distinctIds.Count == 0)
        {
            return new ServiceResult<List<CustomerLookupItemDto>>(ApiResponse<List<CustomerLookupItemDto>>.Ok(new List<CustomerLookupItemDto>()));
        }

        var customers = await _repository.GetByIdsAsync(distinctIds, ct);
        var result = customers.Select(c => new CustomerLookupItemDto
        {
            Id = c.Id,
            FullName = c.FullName,
            Tier = c.Tier,
            IsActive = c.IsActive
        }).ToList();

        return new ServiceResult<List<CustomerLookupItemDto>>(ApiResponse<List<CustomerLookupItemDto>>.Ok(result));
    }

    private async Task<bool> HasRollbackAsync(int customerId, string orderId, CancellationToken ct)
    {
        var rollback = await _repository.GetPointHistoryByOrderAndTypeAsync(customerId, orderId, "Rollback", ct);
        if (rollback != null) return true;
        var redeemRefund = await _repository.GetPointHistoryByOrderAndTypeAsync(customerId, orderId, "RedeemRefund", ct);
        return redeemRefund != null;
    }

    private async Task<PagedResponse<PointHistoryDto>> BuildPagedHistoryAsync(
        int customerId,
        int page,
        int pageSize,
        CancellationToken ct)
    {
        var normalizedPage = Math.Max(1, page);
        var normalizedPageSize = Math.Clamp(pageSize, 1, 100);

        var (items, totalItems) = await _repository.GetPointHistoriesPagedAsync(
            customerId, normalizedPage, normalizedPageSize, ct);

        var dtos = items.Select(h => new PointHistoryDto
        {
            Id = h.Id,
            CustomerId = h.CustomerId,
            PointsChanged = h.PointsChanged,
            PointsBalanceAfter = h.PointsBalanceAfter,
            TransactionType = h.TransactionType,
            ReferenceId = h.ReferenceId,
            Reason = h.Reason,
            CreatedAt = h.CreatedAt
        }).ToList();

        return PagedResponse<PointHistoryDto>.Create(dtos, totalItems, normalizedPage, normalizedPageSize);
    }

    private async Task<ServiceResult<T>> ExecuteWithRetryAsync<T>(
        Func<Task<ServiceResult<T>>> operation,
        Func<Task<ServiceResult<T>?>> onUniqueConflict,
        CancellationToken ct)
    {
        for (int attempt = 0; attempt < MaxConcurrencyRetries; attempt++)
        {
            try
            {
                return await operation();
            }
            catch (DbUpdateConcurrencyException) when (attempt < MaxConcurrencyRetries - 1)
            {
                // Xung đột phiên bản (Version) do cập nhật đồng thời -> tải lại dữ liệu và thử lại
                _repository.ClearTracker();
            }
            catch (DbUpdateException)
            {
                // Xung đột Unique Index trên PointHistories -> trả kết quả idempotent nếu đã tồn tại
                _repository.ClearTracker();
                var fallback = await onUniqueConflict();
                if (fallback != null)
                {
                    return fallback;
                }

                throw;
            }
        }

        // Lần thử cuối không bắt DbUpdateConcurrencyException
        return await operation();
    }

    private static ServiceResult<CustomerDto> BuildMeResult(Customer customer)
    {
        if (!customer.IsActive)
        {
            return new ServiceResult<CustomerDto>(
                ApiResponse<CustomerDto>.Fail("Tài khoản khách hàng của bạn đã bị vô hiệu hóa."), 403);
        }

        return new ServiceResult<CustomerDto>(ApiResponse<CustomerDto>.Ok(MapToDto(customer)));
    }

    private async Task<ServiceResult<CustomerDto>> ApplyProfileUpdateAsync(
        Customer customer,
        UpdateCustomerDto dto,
        CancellationToken ct)
    {
        var phone = NormalizePhone(dto.PhoneNumber);
        if (phone != null && await _repository.ExistsByPhoneAsync(phone, excludeCustomerId: customer.Id, ct: ct))
        {
            return new ServiceResult<CustomerDto>(
                ApiResponse<CustomerDto>.Fail("Số điện thoại này đã được sử dụng bởi khách hàng khác."), 409);
        }

        // Chỉ cập nhật thông tin cá nhân; giữ nguyên Points, TotalSpent, Tier
        customer.FullName = dto.FullName.Trim();
        customer.PhoneNumber = phone;
        customer.Email = dto.Email?.Trim() ?? string.Empty;
        customer.Address = dto.Address?.Trim() ?? string.Empty;
        customer.Version++;

        await _repository.SaveChangesAsync(ct);

        return new ServiceResult<CustomerDto>(
            ApiResponse<CustomerDto>.Ok(MapToDto(customer), "Cập nhật hồ sơ khách hàng thành công."));
    }

    private static string? NormalizePhone(string? phone) =>
        string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();

    private static CustomerDto MapToDto(Customer c, bool alreadyProcessed = false) => new()
    {
        Id = c.Id,
        UserId = c.UserId,
        FullName = c.FullName,
        PhoneNumber = c.PhoneNumber,
        Email = c.Email,
        Address = c.Address,
        Points = c.Points,
        TotalSpent = c.TotalSpent,
        Tier = c.Tier,
        IsActive = c.IsActive,
        CreatedAt = c.CreatedAt,
        AlreadyProcessed = alreadyProcessed
    };
}
