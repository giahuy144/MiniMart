using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AuthService.Data;
using AuthService.DTOs;
using AuthService.Models;
using AuthService.Repositories;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using MiniMart.Shared.Constants;
using MiniMart.Shared.Responses;
using MiniMart.Shared.Security;

namespace AuthService.Services;

public class AuthAccountService : IAuthService
{
    private readonly IUserRepository _userRepository;
    private readonly JwtSettings _jwtSettings;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<AuthAccountService> _logger;

    public AuthAccountService(
        IUserRepository userRepository,
        JwtSettings jwtSettings,
        IHttpClientFactory httpClientFactory,
        ILogger<AuthAccountService> logger)
    {
        _userRepository = userRepository;
        _jwtSettings = jwtSettings;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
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

        // Tạo hồ sơ khách hàng kèm SĐT tại CustomerService; nếu thất bại thì xoá User để bù trừ
        var customerResult = await CreateCustomerProfileAsync(user, cancellationToken);
        if (customerResult != null)
        {
            await CompensateUserAsync(user, cancellationToken);
            return customerResult;
        }

        return ServiceResult<UserDto>.Ok(ToUserDto(user), "Đăng ký tài khoản thành công.", StatusCodes.Status201Created);
    }

    private async Task<ServiceResult<UserDto>?> CreateCustomerProfileAsync(User user, CancellationToken cancellationToken)
    {
        try
        {
            var client = _httpClientFactory.CreateClient("CustomerService");
            var payload = new
            {
                userId = user.Id,
                fullName = user.FullName,
                phoneNumber = user.PhoneNumber,
                email = user.Email,
                address = string.Empty
            };

            var response = await client.PostAsJsonAsync("api/customers", payload, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                return null;
            }

            var message = await TryReadErrorMessageAsync(response, cancellationToken);
            _logger.LogWarning(
                "Không thể tạo hồ sơ Customer cho user {UserId}. Status: {Status}, Message: {Message}",
                user.Id, (int)response.StatusCode, message);

            if (response.StatusCode == HttpStatusCode.Conflict)
            {
                return ServiceResult<UserDto>.Fail(
                    StatusCodes.Status409Conflict,
                    message ?? "Số điện thoại đã được đăng ký khách hàng.");
            }

            if (response.StatusCode == HttpStatusCode.BadRequest)
            {
                return ServiceResult<UserDto>.Fail(
                    StatusCodes.Status400BadRequest,
                    message ?? "Thông tin hồ sơ khách hàng không hợp lệ.");
            }

            return ServiceResult<UserDto>.Fail(
                StatusCodes.Status503ServiceUnavailable,
                "Không thể khởi tạo hồ sơ khách hàng lúc này. Vui lòng thử lại sau.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi gọi CustomerService khi đăng ký user {UserId}", user.Id);

            // Giảm thiểu trường hợp biên: POST đã tạo hồ sơ thành công nhưng AuthService bị timeout
            if (await CustomerProfileExistsByUserIdAsync(user.Id, cancellationToken))
            {
                _logger.LogInformation("Xác nhận hồ sơ Customer cho user {UserId} đã tồn tại sau timeout, giữ nguyên User.", user.Id);
                return null;
            }

            return ServiceResult<UserDto>.Fail(
                StatusCodes.Status503ServiceUnavailable,
                "Không thể kết nối dịch vụ khách hàng để hoàn tất đăng ký. Vui lòng thử lại sau.");
        }
    }

    private async Task<bool> CustomerProfileExistsByUserIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        try
        {
            var client = _httpClientFactory.CreateClient("CustomerService");
            using var checkResponse = await client.GetAsync($"api/customers/by-user/{userId}", cancellationToken);
            return checkResponse.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    private async Task CompensateUserAsync(User user, CancellationToken cancellationToken)
    {
        try
        {
            _userRepository.Delete(user);
            await _userRepository.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Bù trừ xoá user {UserId} thất bại sau khi tạo hồ sơ Customer lỗi", user.Id);
        }
    }

    private static async Task<string?> TryReadErrorMessageAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            var body = await response.Content.ReadFromJsonAsync<ApiResponse<object>>(
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true },
                cancellationToken);
            return body?.Errors?.FirstOrDefault() ?? body?.Message;
        }
        catch
        {
            return null;
        }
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
