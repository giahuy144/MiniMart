using AuthService.DTOs;
using AuthService.Services;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniMart.Shared.Constants;
using MiniMart.Shared.Responses;

namespace AuthService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ApiControllerBase
{
    private readonly IAuthService _authService;
    private readonly IUserService _userService;

    public AuthController(IAuthService authService, IUserService userService)
    {
        _authService = authService;
        _userService = userService;
    }

    [HttpPost("login")]
    public async Task<ActionResult<ApiResponse<AuthResponseDto>>> Login(
        [FromBody] LoginDto dto,
        [FromServices] IValidator<LoginDto> validator,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateAsync<LoginDto, AuthResponseDto>(validator, dto, cancellationToken);
        if (validationError != null) return validationError;

        var result = await _authService.LoginAsync(dto, cancellationToken);
        return FromServiceResult(result);
    }

    [HttpPost("register")]
    public async Task<ActionResult<ApiResponse<UserDto>>> Register(
        [FromBody] RegisterDto dto,
        [FromServices] IValidator<RegisterDto> validator,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateAsync<RegisterDto, UserDto>(validator, dto, cancellationToken);
        if (validationError != null) return validationError;

        var result = await _authService.RegisterAsync(dto, cancellationToken);
        return FromServiceResult(result);
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<ActionResult<ApiResponse<UserDto>>> GetMe(CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
        {
            return Unauthorized(ApiResponse<UserDto>.Fail("Không xác định được danh tính người dùng."));
        }

        var result = await _authService.GetMeAsync(userId, cancellationToken);
        return FromServiceResult(result);
    }

    [Authorize]
    [HttpPut("change-password")]
    public async Task<ActionResult<ApiResponse<bool>>> ChangePassword(
        [FromBody] ChangePasswordDto dto,
        [FromServices] IValidator<ChangePasswordDto> validator,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
        {
            return Unauthorized(ApiResponse<bool>.Fail("Không xác định được danh tính người dùng."));
        }

        var validationError = await ValidateAsync<ChangePasswordDto, bool>(validator, dto, cancellationToken);
        if (validationError != null) return validationError;

        var result = await _authService.ChangePasswordAsync(userId, dto, cancellationToken);
        return FromServiceResult(result);
    }

    [Authorize]
    [HttpPut("profile")]
    public async Task<ActionResult<ApiResponse<UserDto>>> UpdateProfile(
        [FromBody] UpdateProfileDto dto,
        [FromServices] IValidator<UpdateProfileDto> validator,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
        {
            return Unauthorized(ApiResponse<UserDto>.Fail("Không xác định được danh tính người dùng."));
        }

        var validationError = await ValidateAsync<UpdateProfileDto, UserDto>(validator, dto, cancellationToken);
        if (validationError != null) return validationError;

        var result = await _authService.UpdateProfileAsync(userId, dto, cancellationToken);
        return FromServiceResult(result);
    }

    // Legacy endpoints preserved for backward compatibility
    [Authorize(Roles = RoleConstants.Admin)]
    [HttpGet("users")]
    public async Task<ActionResult<ApiResponse<List<UserDto>>>> GetAllUsers(CancellationToken cancellationToken)
    {
        var paged = await _userService.GetUsersAsync(1, 100, null, null, cancellationToken);
        return Ok(ApiResponse<List<UserDto>>.Ok(paged.Data ?? new List<UserDto>(), paged.Message));
    }

    [Authorize(Roles = RoleConstants.Admin)]
    [HttpPatch("users/{id:guid}/toggle-status")]
    public async Task<ActionResult<ApiResponse<UserDto>>> ToggleUserStatus(
        Guid id,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var currentAdminId))
        {
            return Unauthorized(ApiResponse<UserDto>.Fail("Không xác định được danh tính người dùng."));
        }

        var result = await _userService.ToggleUserStatusAsync(id, currentAdminId, cancellationToken);
        return FromServiceResult(result);
    }
}
