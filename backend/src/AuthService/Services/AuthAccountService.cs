using AuthService.Data;
using AuthService.DTOs;
using AuthService.Models;
using AuthService.Repositories;
using Microsoft.AspNetCore.Http;
using MiniMart.Shared.Constants;
using MiniMart.Shared.Security;

namespace AuthService.Services;

public class AuthAccountService : IAuthService
{
    private readonly IUserRepository _userRepository;
    private readonly JwtSettings _jwtSettings;

    public AuthAccountService(IUserRepository userRepository, JwtSettings jwtSettings)
    {
        _userRepository = userRepository;
        _jwtSettings = jwtSettings;
    }

    public async Task<ServiceResult<AuthResponseDto>> LoginAsync(LoginDto dto, CancellationToken cancellationToken = default)
    {
        var identifier = dto.GetIdentifier();
        var user = await _userRepository.GetByUsernameOrEmailAsync(identifier, cancellationToken);

        // Generic error message for invalid credentials or inactive account to prevent account enumeration
        if (user == null || !user.IsActive || !PasswordHasher.VerifyPassword(dto.Password, user.PasswordHash))
        {
            return ServiceResult<AuthResponseDto>.Fail(
                StatusCodes.Status401Unauthorized,
                "Sai thông tin đăng nhập.");
        }

        var token = JwtExtensions.GenerateJwtToken(
            _jwtSettings,
            user.Id.ToString(),
            user.Username,
            user.Email,
            user.Role);

        var response = new AuthResponseDto
        {
            Token = token,
            UserId = user.Id,
            Username = user.Username,
            FullName = user.FullName,
            Email = user.Email,
            PhoneNumber = user.PhoneNumber,
            Role = user.Role,
            ExpiresAt = DateTime.UtcNow.AddMinutes(_jwtSettings.ExpiryMinutes)
        };

        return ServiceResult<AuthResponseDto>.Ok(response, "Đăng nhập thành công.");
    }

    public async Task<ServiceResult<UserDto>> RegisterAsync(RegisterDto dto, CancellationToken cancellationToken = default)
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

        var user = new User
        {
            Username = username,
            FullName = dto.FullName.Trim(),
            Email = email,
            PhoneNumber = phone,
            PasswordHash = PasswordHasher.HashPassword(dto.Password),
            Role = RoleConstants.Customer,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        await _userRepository.AddAsync(user, cancellationToken);
        await _userRepository.SaveChangesAsync(cancellationToken);

        return ServiceResult<UserDto>.Ok(ToUserDto(user), "Đăng ký tài khoản thành công.", StatusCodes.Status201Created);
    }

    public async Task<ServiceResult<UserDto>> GetMeAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await _userRepository.GetByIdAsync(userId, cancellationToken);
        if (user == null)
        {
            return ServiceResult<UserDto>.Fail(StatusCodes.Status404NotFound, "Không tìm thấy thông tin người dùng.");
        }

        return ServiceResult<UserDto>.Ok(ToUserDto(user));
    }

    public async Task<ServiceResult<bool>> ChangePasswordAsync(Guid userId, ChangePasswordDto dto, CancellationToken cancellationToken = default)
    {
        var user = await _userRepository.GetByIdAsync(userId, cancellationToken);
        if (user == null)
        {
            return ServiceResult<bool>.Fail(StatusCodes.Status404NotFound, "Không tìm thấy thông tin người dùng.");
        }

        if (!PasswordHasher.VerifyPassword(dto.OldPassword, user.PasswordHash))
        {
            return ServiceResult<bool>.Fail(StatusCodes.Status400BadRequest, "Mật khẩu cũ không chính xác.");
        }

        user.PasswordHash = PasswordHasher.HashPassword(dto.NewPassword);
        await _userRepository.SaveChangesAsync(cancellationToken);

        return ServiceResult<bool>.Ok(true, "Đổi mật khẩu thành công.");
    }

    public async Task<ServiceResult<UserDto>> UpdateProfileAsync(Guid userId, UpdateProfileDto dto, CancellationToken cancellationToken = default)
    {
        var user = await _userRepository.GetByIdAsync(userId, cancellationToken);
        if (user == null)
        {
            return ServiceResult<UserDto>.Fail(StatusCodes.Status404NotFound, "Không tìm thấy thông tin người dùng.");
        }

        var phone = dto.PhoneNumber.Trim();
        if (!string.IsNullOrEmpty(phone) && await _userRepository.ExistsByPhoneNumberAsync(phone, userId, cancellationToken))
        {
            return ServiceResult<UserDto>.Fail(StatusCodes.Status409Conflict, "Số điện thoại đã được sử dụng bởi tài khoản khác.");
        }

        user.FullName = dto.FullName.Trim();
        user.PhoneNumber = phone;
        await _userRepository.SaveChangesAsync(cancellationToken);

        return ServiceResult<UserDto>.Ok(ToUserDto(user), "Cập nhật thông tin cá nhân thành công.");
    }

    internal static UserDto ToUserDto(User user) => new()
    {
        Id = user.Id,
        Username = user.Username,
        FullName = user.FullName,
        Email = user.Email,
        PhoneNumber = user.PhoneNumber,
        Role = user.Role,
        IsActive = user.IsActive,
        CreatedAt = user.CreatedAt
    };
}
