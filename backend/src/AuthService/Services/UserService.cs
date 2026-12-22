using AuthService.Data;
using AuthService.DTOs;
using AuthService.Models;
using AuthService.Repositories;
using Microsoft.AspNetCore.Http;
using MiniMart.Shared.Constants;
using MiniMart.Shared.Responses;

namespace AuthService.Services;

public class UserService : IUserService
{
    private readonly IUserRepository _userRepository;

    private static readonly Dictionary<string, string> CanonicalRoles = new(StringComparer.OrdinalIgnoreCase)
    {
        [RoleConstants.Admin] = RoleConstants.Admin,
        [RoleConstants.Cashier] = RoleConstants.Cashier,
        [RoleConstants.Stockkeeper] = RoleConstants.Stockkeeper,
        [RoleConstants.PromotionManager] = RoleConstants.PromotionManager,
        [RoleConstants.Customer] = RoleConstants.Customer
    };

    public UserService(IUserRepository userRepository)
    {
        _userRepository = userRepository;
    }

    public async Task<PagedResponse<UserDto>> GetUsersAsync(
        int page,
        int pageSize,
        string? search,
        string? role,
        CancellationToken cancellationToken = default)
    {
        page = page < 1 ? 1 : page;
        pageSize = pageSize < 1 ? 20 : Math.Min(pageSize, 100);

        var (items, totalItems) = await _userRepository.GetPagedAsync(page, pageSize, search, role, cancellationToken);
        var dtos = items.Select(AuthAccountService.ToUserDto).ToList();

        return PagedResponse<UserDto>.Create(dtos, totalItems, page, pageSize);
    }

    public async Task<ServiceResult<UserDto>> GetUserByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var user = await _userRepository.GetByIdAsync(id, cancellationToken);
        if (user == null)
        {
            return ServiceResult<UserDto>.Fail(StatusCodes.Status404NotFound, "Không tìm thấy tài khoản.");
        }

        return ServiceResult<UserDto>.Ok(AuthAccountService.ToUserDto(user));
    }

    public async Task<ServiceResult<UserDto>> CreateUserAsync(CreateUserDto dto, CancellationToken cancellationToken = default)
    {
        var username = dto.Username.Trim();
        var email = dto.Email.Trim().ToLowerInvariant();
        var phone = dto.PhoneNumber?.Trim() ?? string.Empty;

        if (await _userRepository.ExistsByUsernameAsync(username, null, cancellationToken))
        {
            return ServiceResult<UserDto>.Fail(StatusCodes.Status409Conflict, "Tên đăng nhập đã tồn tại trong hệ thống.");
        }

        if (await _userRepository.ExistsByEmailAsync(email, null, cancellationToken))
        {
            return ServiceResult<UserDto>.Fail(StatusCodes.Status409Conflict, "Email đã được sử dụng bởi tài khoản khác.");
        }

        if (!string.IsNullOrEmpty(phone) && await _userRepository.ExistsByPhoneNumberAsync(phone, null, cancellationToken))
        {
            return ServiceResult<UserDto>.Fail(StatusCodes.Status409Conflict, "Số điện thoại đã được sử dụng bởi tài khoản khác.");
        }

        var canonicalRole = CanonicalRoles[dto.Role.Trim()];
        var user = new User
        {
            Username = username,
            Email = email,
            PhoneNumber = phone,
            FullName = dto.FullName.Trim(),
            PasswordHash = PasswordHasher.HashPassword(dto.Password),
            Role = canonicalRole,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        await _userRepository.AddAsync(user, cancellationToken);
        await _userRepository.SaveChangesAsync(cancellationToken);

        return ServiceResult<UserDto>.Ok(AuthAccountService.ToUserDto(user), "Tạo tài khoản nội bộ thành công.", StatusCodes.Status201Created);
    }

    public async Task<ServiceResult<UserDto>> UpdateUserRoleAsync(
        Guid targetUserId,
        Guid currentAdminId,
        UpdateUserRoleDto dto,
        CancellationToken cancellationToken = default)
    {
        var user = await _userRepository.GetByIdAsync(targetUserId, cancellationToken);
        if (user == null)
        {
            return ServiceResult<UserDto>.Fail(StatusCodes.Status404NotFound, "Không tìm thấy tài khoản.");
        }

        var canonicalRole = CanonicalRoles[dto.Role.Trim()];
        if (targetUserId == currentAdminId && !string.Equals(canonicalRole, RoleConstants.Admin, StringComparison.OrdinalIgnoreCase))
        {
            return ServiceResult<UserDto>.Fail(StatusCodes.Status400BadRequest, "Admin không thể tự hạ quyền của chính mình.");
        }

        user.Role = canonicalRole;
        await _userRepository.SaveChangesAsync(cancellationToken);

        return ServiceResult<UserDto>.Ok(AuthAccountService.ToUserDto(user), "Cập nhật vai trò thành công.");
    }

    public async Task<ServiceResult<UserDto>> UpdateUserStatusAsync(
        Guid targetUserId,
        Guid currentAdminId,
        UpdateUserStatusDto dto,
        CancellationToken cancellationToken = default)
    {
        var user = await _userRepository.GetByIdAsync(targetUserId, cancellationToken);
        if (user == null)
        {
            return ServiceResult<UserDto>.Fail(StatusCodes.Status404NotFound, "Không tìm thấy tài khoản.");
        }

        if (targetUserId == currentAdminId && !dto.IsActive)
        {
            return ServiceResult<UserDto>.Fail(StatusCodes.Status400BadRequest, "Admin không thể tự khóa tài khoản của chính mình.");
        }

        user.IsActive = dto.IsActive;
        await _userRepository.SaveChangesAsync(cancellationToken);

        var message = user.IsActive ? "Đã mở khóa tài khoản." : "Đã khóa tài khoản.";
        return ServiceResult<UserDto>.Ok(AuthAccountService.ToUserDto(user), message);
    }

    public async Task<ServiceResult<UserDto>> ToggleUserStatusAsync(
        Guid targetUserId,
        Guid currentAdminId,
        CancellationToken cancellationToken = default)
    {
        var user = await _userRepository.GetByIdAsync(targetUserId, cancellationToken);
        if (user == null)
        {
            return ServiceResult<UserDto>.Fail(StatusCodes.Status404NotFound, "Không tìm thấy tài khoản.");
        }

        return await UpdateUserStatusAsync(
            targetUserId,
            currentAdminId,
            new UpdateUserStatusDto { IsActive = !user.IsActive },
            cancellationToken);
    }
}
