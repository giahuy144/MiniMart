using AuthService.DTOs;

namespace AuthService.Services;

public interface IAuthService
{
    Task<ServiceResult<AuthResponseDto>> LoginAsync(LoginDto dto, CancellationToken cancellationToken = default);
    Task<ServiceResult<UserDto>> RegisterAsync(RegisterDto dto, CancellationToken cancellationToken = default);
    Task<ServiceResult<UserDto>> GetMeAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<ServiceResult<bool>> ChangePasswordAsync(Guid userId, ChangePasswordDto dto, CancellationToken cancellationToken = default);
    Task<ServiceResult<UserDto>> UpdateProfileAsync(Guid userId, UpdateProfileDto dto, CancellationToken cancellationToken = default);
}
