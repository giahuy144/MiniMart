using AuthService.DTOs;
using MiniMart.Shared.Responses;

namespace AuthService.Services;

public interface IUserService
{
    Task<PagedResponse<UserDto>> GetUsersAsync(
        int page,
        int pageSize,
        string? search,
        string? role,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<UserDto>> GetUserByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ServiceResult<UserDto>> CreateUserAsync(CreateUserDto dto, CancellationToken cancellationToken = default);
    Task<ServiceResult<UserDto>> UpdateUserRoleAsync(
        Guid targetUserId,
        Guid currentAdminId,
        UpdateUserRoleDto dto,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<UserDto>> UpdateUserStatusAsync(
        Guid targetUserId,
        Guid currentAdminId,
        UpdateUserStatusDto dto,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<UserDto>> ToggleUserStatusAsync(
        Guid targetUserId,
        Guid currentAdminId,
        CancellationToken cancellationToken = default);
}
