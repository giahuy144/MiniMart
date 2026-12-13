using System.Security.Claims;
using AuthService.Services;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using MiniMart.Shared.Responses;

namespace AuthService.Controllers;

public abstract class ApiControllerBase : ControllerBase
{
    protected bool TryGetCurrentUserId(out Guid userId)
    {
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub");
        return Guid.TryParse(userIdValue, out userId);
    }

    protected async Task<ActionResult<ApiResponse<TResponse>>?> ValidateAsync<TDto, TResponse>(
        IValidator<TDto> validator,
        TDto dto,
        CancellationToken cancellationToken)
    {
        var validationResult = await validator.ValidateAsync(dto, cancellationToken);
        if (validationResult.IsValid)
        {
            return null;
        }

        var errors = validationResult.Errors
            .Select(e => e.ErrorMessage)
            .Distinct()
            .ToList();

        return BadRequest(ApiResponse<TResponse>.Fail("Dữ liệu đầu vào không hợp lệ.", errors));
    }

    protected ActionResult<ApiResponse<T>> FromServiceResult<T>(ServiceResult<T> result)
    {
        return StatusCode(result.StatusCode, result.Response);
    }
}
