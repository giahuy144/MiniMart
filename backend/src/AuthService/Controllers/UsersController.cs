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
[Authorize(Roles = RoleConstants.Admin)]
public class UsersController : ApiControllerBase
{
    private readonly IUserService _userService;

    public UsersController(IUserService userService)
    {
        _userService = userService;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResponse<UserDto>>> GetUsers(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        [FromQuery] string? role = null,
        CancellationToken cancellationToken = default)
    {
        var result = await _userService.GetUsersAsync(page, pageSize, search, role, cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<UserDto>>> GetUserById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var result = await _userService.GetUserByIdAsync(id, cancellationToken);
        return FromServiceResult(result);
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<UserDto>>> CreateUser(
        [FromBody] CreateUserDto dto,
        [FromServices] IValidator<CreateUserDto> validator,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateAsync<CreateUserDto, UserDto>(validator, dto, cancellationToken);
        if (validationError != null) return validationError;

        var result = await _userService.CreateUserAsync(dto, cancellationToken);
        return FromServiceResult(result);
    }

    [HttpPut("{id:guid}/role")]
    public async Task<ActionResult<ApiResponse<UserDto>>> UpdateUserRole(
        Guid id,
        [FromBody] UpdateUserRoleDto dto,
        [FromServices] IValidator<UpdateUserRoleDto> validator,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var currentAdminId))
        {
            return Unauthorized(ApiResponse<UserDto>.Fail("Không xác định được danh tính người dùng."));
        }

        var validationError = await ValidateAsync<UpdateUserRoleDto, UserDto>(validator, dto, cancellationToken);
        if (validationError != null) return validationError;

        var result = await _userService.UpdateUserRoleAsync(id, currentAdminId, dto, cancellationToken);
        return FromServiceResult(result);
    }

    [HttpPut("{id:guid}/status")]
    public async Task<ActionResult<ApiResponse<UserDto>>> UpdateUserStatus(
        Guid id,
        [FromBody] UpdateUserStatusDto dto,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var currentAdminId))
        {
            return Unauthorized(ApiResponse<UserDto>.Fail("Không xác định được danh tính người dùng."));
        }

        var result = await _userService.UpdateUserStatusAsync(id, currentAdminId, dto, cancellationToken);
        return FromServiceResult(result);
    }
}
